using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;

namespace FreelderApp
{
    internal static class SecurityTests
    {
        private static int failures;
        private static void Check(bool condition, string name)
        {
            Console.WriteLine((condition ? "PASS: " : "FAIL: ") + name);
            if (!condition) failures++;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteFile(string path);

        private static DeleteRowTarget Snapshot(string path)
        { return new DeleteRowTarget(path, false, false, NativeFileDelete.ReadIdentity(path)); }
        private static bool DeleteVerified(DeleteRowTarget row)
        {
            int error;
            using (var pending = NativeFileDelete.OpenVerified(row, out error))
            {
                if (pending == null) { Console.WriteLine("OpenVerified error: " + error); return false; }
                bool ok = pending.MarkForDeletion(out error);
                if (!ok) Console.WriteLine("MarkForDeletion error: " + error);
                return ok;
            }
        }
        private static bool ExistsExact(string path)
        {
            string resolved; bool directory; int error;
            return NativePath.TryResolve(path, out resolved, out directory, out error);
        }
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--child") { System.Threading.Thread.Sleep(30000); return; }
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Run();
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("FAIL: Unhandled test exception: " + ex);
            }
            Console.WriteLine("Failures: " + failures);
            Environment.ExitCode = failures == 0 ? 0 : 1;
        }
        private static void Run()
        {
            var assembly = typeof(Program).Assembly;
            Check(assembly.GetName().Version.ToString() == "0.3.4.0", "Assembly version 0.3.4.0");
            var product = (System.Reflection.AssemblyProductAttribute)Attribute.GetCustomAttribute(assembly, typeof(System.Reflection.AssemblyProductAttribute));
            Check(product != null && product.Product == "Freelder", "Assembly product metadata");
            var info = (System.Reflection.AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(assembly, typeof(System.Reflection.AssemblyInformationalVersionAttribute));
            Check(info != null && info.InformationalVersion == "0.3.4", "Assembly informational version");
            string exact;
            Check(NativePath.TryExactPath(@"C:\test\file. ", out exact) && exact == @"\\?\C:\test\file. ", "Preserve trailing dot and space");
            Check(NativePath.TryExactPath(@"\\server\share\file", out exact) && exact == @"\\?\UNC\server\share\file", "UNC path");
            Check(NativePath.TryExactPath(@"C:\", out exact), "Drive root");
            foreach (string bad in new[] { @"C:relative", @"C:\a\..\b", @"C:\a\*", @"C:\a:stream", @"\\.\PhysicalDrive0", @"\\?\GLOBALROOT\Device\HarddiskVolume1", @"relative.txt", @"C:\a\\b" })
                Check(!NativePath.TryExactPath(bad, out exact), "Reject unsafe path: " + bad);
            var result = new ScanResult();
            result.Items.Add(new LockItem { ProcessId = 123, IsProtected = false });
            result.Items.Add(new LockItem { ProcessId = 123, IsProtected = true });
            Check(!result.HasReleasableProcesses, "Protected row vetoes same PID");
            result.SkippedPathCount = 1;
            Check(result.ScanWarning.Length > 0, "Partial scan warning");
            string root = Path.Combine(Path.GetTempPath(), "Freelder-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string normal = Path.Combine(root, "file");
            string odd = @"\\?\" + normal + ".";
            string replacement = Path.Combine(root, "replacement.txt");
            string moved = Path.Combine(root, "moved.txt");
            string locked = Path.Combine(root, "locked.txt");
            string readOnly = Path.Combine(root, "readonly.txt");
            try
            {
                File.WriteAllText(normal, "keep me");
                Check(NativeFileDelete.RefreshMissing(odd, out failuresDummy) && File.ReadAllText(normal) == "keep me", "Missing anomalous name leaves normal sibling intact");
                IntPtr h = CreateFile(odd, 0x40000000, 7, IntPtr.Zero, 1, 0x80, IntPtr.Zero);
                Check(h != new IntPtr(-1), "Create exact trailing-dot file");
                if (h != new IntPtr(-1))
                {
                    CloseHandle(h);
                    Check(ExistsExact(odd) && File.Exists(normal), "Both names exist");
                    Check(DeleteVerified(Snapshot(odd)), "Delete exact anomalous file");
                    Check(!ExistsExact(odd) && File.ReadAllText(normal) == "keep me", "Normal sibling untouched");
                }
                File.WriteAllText(replacement, "original");
                var old = Snapshot(replacement);
                File.Move(replacement, moved);
                File.WriteAllText(replacement, "replacement");
                int error;
                using (var pending = NativeFileDelete.OpenVerified(old, out error))
                    Check(pending == null && File.ReadAllText(replacement) == "replacement", "Reject replacement after scan");
                using (var pending = NativeFileDelete.OpenVerified(Snapshot(replacement), out error))
                    Check(pending != null, "Open verified file for confirmation");
                Check(File.Exists(replacement), "Cancel leaves file intact");
                File.WriteAllText(locked, "locked");
                var lockRow = Snapshot(locked);
                using (var stream = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var pending = NativeFileDelete.OpenVerified(lockRow, out error))
                    Check(pending == null, "Respect sharing violation");
                File.WriteAllText(readOnly, "readonly");
                File.SetAttributes(readOnly, FileAttributes.ReadOnly);
                bool deleted = DeleteVerified(Snapshot(readOnly));
                if (deleted) Check(!File.Exists(readOnly), "Read-only deletion");
                else Check((File.GetAttributes(readOnly) & FileAttributes.ReadOnly) != 0, "Unsupported read-only deletion preserves attributes");
                Check(DeleteVerified(Snapshot(replacement)) && !File.Exists(replacement), "Ordinary verified deletion");
                using (var child = Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--child") { UseShellExecute = false, CreateNoWindow = true }))
                {
                    try
                    {
                        long start;
                        Check(SafetyRules.TryGetStartTime(child.Handle, out start), "Read child creation time");
                        var item = new LockItem { ProcessId = child.Id, ProcessName = child.ProcessName, ProcessStartTime = start + 1 };
                        string reason;
                        Check(!SafetyRules.VerifyProcess(child, item, out reason), "Reject mismatched process creation time");
                        item.ProcessStartTime = start;
                        Check(SafetyRules.VerifyProcess(child, item, out reason), "Verify known test child");
                        item.IsProtected = true;
                        Check(!SafetyRules.VerifyProcess(child, item, out reason), "Reject protected child");

                    }
                    finally { if (!child.HasExited) { child.Kill(); child.WaitForExit(5000); } }
                }
            }
            catch (Exception ex) { failures++; Console.WriteLine(ex); }
            finally
            {
                DeleteFile(odd);
                foreach (string path in new[] { normal, replacement, moved, locked, readOnly })
                    if (File.Exists(path)) { File.SetAttributes(path, FileAttributes.Normal); File.Delete(path); }
                Directory.Delete(root, false);
            }
            RunPerformanceTests();
            RunLanguageTests();
            RunPickerTests();
            RunPickerInputTests();
            DiagnoseReportedFolder();
            RunPickerUiTests();
        }
        private static void RunPerformanceTests()
        {
            string root = Path.Combine(Path.GetTempPath(), "Freelder-scan-" + Guid.NewGuid().ToString("N"));
            string sub = Path.Combine(root, "sub");
            string file = Path.Combine(root, "one.txt");
            Directory.CreateDirectory(sub);
            try
            {
                File.WriteAllText(file, "one");
                File.WriteAllText(Path.Combine(sub, "two.txt"), "two");
                var progress = new System.Collections.Generic.List<ScanProgress>();
                var scan = TargetScanner.Scan(root, CancellationToken.None, progress.Add);
                Check(scan.ResolveError == 0 && scan.TargetIsDirectory && scan.FilesScanned == 2 && scan.DirectoriesScanned == 2, "Directory scan counts root, child and two files");
                Check(progress.Count >= 2 && progress[0].Files == 0 && progress[progress.Count - 1].Files == 2 && progress[0].Percent == -1, "Directory progress snapshots and unknown total");
                var single = TargetScanner.Scan(file, CancellationToken.None, null);
                Check(single.ResolveError == 0 && !single.TargetIsDirectory && single.FilesScanned == 1 && single.DirectoriesScanned == 0, "Single file count");
                var missing = TargetScanner.Scan(Path.Combine(root, "missing.txt"), CancellationToken.None, null);
                Check(missing.ResolveError != 0 && missing.FilesScanned == 0, "Missing target is not a successful scan");
                using (var cancel = new CancellationTokenSource())
                {
                    cancel.Cancel();
                    bool stopped = false;
                    try { TargetScanner.Scan(root, cancel.Token, null); } catch (OperationCanceledException) { stopped = true; }
                    Check(stopped, "Pre-cancelled scan stops");
                    stopped = false;
                    try { DirectHandleScanner.GetProcessesHoldingPath(file, cancel.Token); } catch (OperationCanceledException) { stopped = true; }
                    Check(stopped, "Handle scanner respects pre-cancellation");
                }
                using (var cancel = new CancellationTokenSource())
                {
                    bool stopped = false;
                    try { TargetScanner.Scan(root, cancel.Token, delegate(ScanProgress update) { cancel.Cancel(); }); } catch (OperationCanceledException) { stopped = true; }
                    Check(stopped, "Cancellation during scan discards result");
                }
                using (var cancel = new CancellationTokenSource())
                {
                    string exactRoot;
                    NativePath.TryExactPath(root, out exactRoot);
                    int visits = 0;
                    bool stopped = false;
                    try { NativePath.Enumerate(exactRoot, cancel.Token, delegate(NativePath.Entry entry) { visits++; cancel.Cancel(); }); } catch (OperationCanceledException) { stopped = true; }
                    Check(stopped && visits == 1, "Streaming enumeration stops after cancellation");
                }
                var again = TargetScanner.Scan(root, CancellationToken.None, null);
                Check(again.FilesScanned == 2 && File.ReadAllText(file) == "one", "Rescan works and files are unchanged");
                string report = ScanReport.Format(root, "Completata", "test", new ScanProgress(scan, 100), scan, TimeSpan.Zero);
                Check(report.Contains("Freelder 0.3.4") && report.Contains("File analizzati: 2") && report.Contains("Cartelle analizzate: 2") && report.Contains(root), "Report includes version, path and counts");
                string partial = ScanReport.Format(root, "Annullata", "test", null, null, TimeSpan.Zero);
                Check(partial.Contains("Annullata") && !partial.Contains("Accesso DELETE radice"), "Cancelled report does not imply a verified result");
            }
            catch (Exception ex) { failures++; Console.WriteLine(ex); }
            finally { Directory.Delete(root, true); }
        }
        private static void RunLanguageTests()
        {
            Check(!Language.Resolve(null, "it"), "Italian Windows default");
            Check(Language.Resolve(null, "de"), "English fallback for unsupported locale");
            Check(Language.Resolve("en", "it") && !Language.Resolve("it", "en"), "Saved language overrides system language");
            Check(!Language.Resolve("invalid", "it"), "Invalid saved preference falls back to system language");
            Language.Select(true);
            try
            {
                Check(Language.Text("Italiano", "English") == "English", "English text selection");
                var scan = new ScanResult { FilesScanned = 2, DirectoriesScanned = 1, SkippedPathCount = 1 };
                string report = ScanReport.Format(@"C:\test", "Completed", "test", new ScanProgress(scan, 100), scan, TimeSpan.Zero);
                Check(report.Contains("Files scanned: 2") && report.Contains("Folders scanned: 1") && report.Contains(@"C:\test"), "English report preserves path and counts");
                Check(scan.ScanWarning.Contains("Partial scan:") && scan.ScanWarning.Contains("skipped"), "English partial scan warning");
                var item = new LockItem { ProcessId = 123, IsProtected = true, ProtectionReason = "test" };
                Check(item.SafetyText == "PROTECTED — test", "English protected process label");
            }
            finally { Language.Select(false); }
            Check(Language.Text("Italiano", "English") == "Italiano", "Italian text selection restored");
        }
        private static void RunPickerTests()
        {
            string root = Path.Combine(Path.GetTempPath(), "Freelder-picker-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(root, "locked.txt");
            string sub = Path.Combine(root, "sub");
            Directory.CreateDirectory(sub);
            try
            {
                File.WriteAllText(file, "demo");
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    int error;
                    string selected;
                    var items = PathPicker.ReadEntries(root, false, out error);
                    Check(error == 0 && items.Exists(delegate(NativePath.Entry entry) { return !entry.IsDirectory && NativePath.ToDisplayPath(entry.Path) == file; }), "Picker lists exclusively locked file");
                    Check(PathPicker.TrySelect(file, false, out selected, out error) && NativePath.ToDisplayPath(selected) == file, "Picker accepts exclusively locked file");
                    var scan = TargetScanner.Scan(selected, CancellationToken.None, null);
                    Check(!PathPicker.TrySelect(file, true, out selected, out error), "Folder picker rejects file");
                    Check(scan.ResolveError == 0 && scan.FilesScanned == 1 && scan.RootDeleteState == DeleteProbeState.SharingViolation, "Selected exclusive file can be scanned");
                }
                int e;
                string exact;
                Check(PathPicker.TrySelect(sub, true, out exact, out e) && NativePath.ToDisplayPath(exact) == sub, "Picker accepts folder");
                Check(!PathPicker.TrySelect(sub, false, out exact, out e), "File picker rejects folder");
                Check(!PathPicker.TrySelect(Path.Combine(root, "missing.txt"), false, out exact, out e), "Picker rejects missing file");
                Check(!PathPicker.TrySelect(@"C:\a\..\b", false, out exact, out e), "Picker rejects unsafe path");
                Check(PathPicker.ReadEntries(root, true, out e).Count == 1 && e == 0, "Folder picker filters files");
                Check(PathPicker.ParentOf(@"C:\one") == @"C:\" && PathPicker.ParentOf(@"C:\") == null && PathPicker.ParentOf(@"\\server\share") == null && PathPicker.ParentOf(@"\\server\share\sub") == @"\\server\share", "Picker parent navigation respects roots");
                string withSlash = root + "\\";
                bool navigate;
                Check(PathPicker.ReadEntries(withSlash, false, out e).Count == 2 && e == 0, "Picker lists folder with trailing separator");
                Check(PathPicker.ResolveAction(withSlash, false, true, out exact, out navigate, out e) && navigate && NativePath.ToDisplayPath(exact) == root, "Go navigates typed folder with trailing separator");
                Check(PathPicker.ResolveAction(withSlash, false, false, out exact, out navigate, out e) && navigate && NativePath.ToDisplayPath(exact) == root, "Scan file navigates typed folder instead of rejecting it");
                Check(PathPicker.ResolveAction(sub + "\\", true, false, out exact, out navigate, out e) && !navigate && NativePath.ToDisplayPath(exact) == sub, "Scan folder accepts trailing separator");
                Check(PathPicker.ResolveAction(sub + "\\", true, true, out exact, out navigate, out e) && navigate, "Go navigates in folder picker");
                Check(!PathPicker.ResolveAction(file + "\\", false, false, out exact, out navigate, out e), "File with trailing separator is not silently selected");
                Check(!PathPicker.ResolveAction(root + "\\\\", false, true, out exact, out navigate, out e), "Picker rejects repeated trailing separators");
                Check(PathPicker.ResolveAction(@"\\?\" + withSlash, false, true, out exact, out navigate, out e) && navigate && NativePath.ToDisplayPath(exact) == root, "Extended folder path with trailing separator");
                Check(PathPicker.ResolveAction(root, false, false, out exact, out navigate, out e) && navigate, "Scan file navigates folder without separator");
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Check(PathPicker.ResolveAction(file, false, true, out exact, out navigate, out e) && !navigate && NativePath.ToDisplayPath(exact) == file, "Go accepts exclusively locked file");
                    Check(PathPicker.ResolveAction(file, false, false, out exact, out navigate, out e) && !navigate && NativePath.ToDisplayPath(exact) == file, "Scan file accepts exclusively locked file");
                }
            }
            finally { Directory.Delete(root, true); }
        }
        private static void RunPickerInputTests()
        {
            string exact, display;
            bool trailing;
            const string demo = @"C:\Users\Public\Documents\Freelder-Demo";
            Check(PathPicker.TryPrepareInput(demo + "\\", out exact, out display, out trailing) && trailing && display == demo, "Prepare reported demo folder with trailing separator");
            Check(PathPicker.TryPrepareInput("\"" + demo + "\\\"", out exact, out display, out trailing) && trailing && display == demo, "Prepare quoted demo folder");
            Check(PathPicker.TryPrepareInput(demo + "\r\n", out exact, out display, out trailing) && !trailing && display == demo, "Prepare pasted line ending");
            Check(PathPicker.TryPrepareInput(@"\\?\" + demo + "\\", out exact, out display, out trailing) && trailing && display == demo, "Prepare extended demo folder");
            Check(PathPicker.TryPrepareInput(@"C:\test\file. ", out exact, out display, out trailing) && display == @"C:\test\file. " && !PathPicker.IsOrdinaryPath(display), "Keep anomalous file on exact native path");
            Check(!PathPicker.TryPrepareInput(@"\\?\GLOBALROOT\Device\HarddiskVolume1\", out exact, out display, out trailing) && !PathPicker.TryPrepareInput(@"C:\a\..\b", out exact, out display, out trailing), "Reject unsafe namespace and traversal");
            Check(!PathPicker.IsOrdinaryPath(@"C:\test\CON.txt") && !PathPicker.IsOrdinaryPath(@"C:\test\COM1") && !PathPicker.IsOrdinaryPath(@"C:\test\folder.\file"), "No ordinary fallback for aliases and anomalous components");
            Check(PathPicker.IsOrdinaryPath(demo) && PathPicker.IsOrdinaryPath(@"C:\"), "Ordinary Windows directory recognized");
        }

        private static DialogResult RunModal(Form form, Func<bool> step)
        {
            Exception failure = null;
            Stopwatch clock = Stopwatch.StartNew();
            using (var timer = new System.Windows.Forms.Timer())
            {
                timer.Interval = 50;
                timer.Tick += delegate
                {
                    timer.Stop();
                    try
                    {
                        if (clock.ElapsedMilliseconds > 15000)
                            throw new TimeoutException("Timed out waiting for GUI test step: " + form.Text);
                        if (step())
                        {
                            if (form.DialogResult == DialogResult.None) form.DialogResult = DialogResult.Cancel;
                        }
                        else timer.Start();
                    }
                    catch (Exception ex)
                    {
                        failure = ex;
                        form.DialogResult = DialogResult.Cancel;
                    }
                };
                form.Shown += delegate { timer.Start(); };
                DialogResult result;
                try { result = form.ShowDialog(); }
                finally { timer.Stop(); }
                if (failure != null) throw new InvalidOperationException("GUI test failed: " + form.Text, failure);
                return result;
            }
        }

        private static bool ButtonFits(Button button)
        {
            for (Control current = button; current.Parent != null; current = current.Parent)
                if (!current.Parent.ClientRectangle.Contains(current.Bounds)) return false;
            Size text = TextRenderer.MeasureText(button.Text, button.Font);
            return button.ClientSize.Width >= text.Width && button.ClientSize.Height >= text.Height;
        }

        private static bool AllButtonsFit(Control root)
        {
            Button b = root as Button;
            if (b != null && !ButtonFits(b)) return false;
            foreach (Control child in root.Controls) if (!AllButtonsFit(child)) return false;
            return true;
        }

        private static T FindControl<T>(Control root, string name) where T : Control
        {
            return (T)root.Controls.Find(name, true)[0];
        }

        private static bool HasRow(ListView entries, string name)
        {
            foreach (ListViewItem row in entries.Items) if (row.Text == name) return true;
            return false;
        }

        private static void RunPickerUiTests()
        {
            string root = Path.Combine(Path.GetTempPath(), "Freelder-ui-" + Guid.NewGuid().ToString("N"));
            string demo = Path.Combine(root, "Freelder-Demo");
            string file = Path.Combine(demo, "locked-demo.txt");
            Directory.CreateDirectory(demo);
            bool previous = Language.IsEnglish;
            try
            {
                File.WriteAllText(file, "demo");
                foreach (bool english in new[] { false, true })
                {
                    Language.Select(english);
                    string suffix = english ? " (EN)" : " (IT)";
                    Console.WriteLine("INFO: File picker modal test" + suffix);
                    using (var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    using (var picker = new PathPicker(false, root))
                    {
                        var go = FindControl<Button>(picker, "goButton");
                        var box = FindControl<TextBox>(picker, "pathBox");
                        var list = FindControl<ListView>(picker, "entries");
                        var select = FindControl<Button>(picker, "selectButton");
                        int stage = 0;
                        DialogResult result = RunModal(picker, delegate
                        {
                            if (!go.Enabled) return false;
                            if (stage == 0)
                            {
                                Check(HasRow(list, "Freelder-Demo"), "Picker window opens with directory list" + suffix);
                                picker.Size = picker.MinimumSize;
                                picker.PerformLayout();
                                stage = 1;
                                return false;
                            }
                            if (stage == 1)
                            {
                                Check(AllButtonsFit(picker), "Picker buttons fit at minimum size" + suffix);
                                box.Text = demo + "\\";
                                go.PerformClick();
                                stage = 2;
                                return false;
                            }
                            if (stage == 2)
                            {
                                Check(box.Text == demo && HasRow(list, "locked-demo.txt") && !HasRow(list, "Freelder-Demo"), "Go button navigates typed folder and refreshes listing" + suffix);
                                foreach (ListViewItem row in list.Items)
                                    if (row.Text == "locked-demo.txt") { row.Selected = true; row.Focused = true; break; }
                                stage = 3;
                                return false;
                            }
                            Check(box.Text == file, "Selecting locked file row updates full path" + suffix);
                            select.PerformClick();
                            return true;
                        });
                        Check(result == DialogResult.OK && picker.SelectedPath != null && NativePath.ToDisplayPath(picker.SelectedPath) == file, "Scan file button accepts exclusively locked path" + suffix);
                    }
                    Console.WriteLine("INFO: File picker disposed" + suffix);
                    Console.WriteLine("INFO: Folder picker modal test" + suffix);
                    using (var picker = new PathPicker(true, root))
                    {
                        var go = FindControl<Button>(picker, "goButton");
                        var box = FindControl<TextBox>(picker, "pathBox");
                        var select = FindControl<Button>(picker, "selectButton");
                        DialogResult result = RunModal(picker, delegate
                        {
                            if (!go.Enabled) return false;
                            Check(HasRow(FindControl<ListView>(picker, "entries"), "Freelder-Demo"), "Folder picker loads" + suffix);
                            box.Text = demo + "\\";
                            select.PerformClick();
                            return true;
                        });
                        Check(result == DialogResult.OK && picker.SelectedPath != null && NativePath.ToDisplayPath(picker.SelectedPath) == demo, "Scan folder button accepts typed folder with separator" + suffix);
                    }
                    Console.WriteLine("INFO: Folder picker disposed" + suffix);
                    Console.WriteLine("INFO: Main window layout test" + suffix);
                    using (var main = new MainForm())
                    {
                        int stage = 0;
                        RunModal(main, delegate
                        {
                            if (stage++ == 0)
                            {
                                main.Size = main.MinimumSize;
                                main.PerformLayout();
                                return false;
                            }
                            Check(AllButtonsFit(main), "Main window buttons fit at minimum size" + suffix);
                            return true;
                        });
                    }
                    Console.WriteLine("INFO: Main window disposed" + suffix);
                }
            }
            catch (Exception ex) { failures++; Console.WriteLine("FAIL: UI regression: " + ex); }
            finally { Language.Select(previous); Directory.Delete(root, true); }
        }
        private static void DiagnoseReportedFolder()
        {
            const string demo = @"C:\Users\Public\Documents\Freelder-Demo";
            string exact, display;
            bool trailing, directory, navigate;
            int error;
            bool syntax = PathPicker.TryPrepareInput(demo + "\\", out exact, out display, out trailing);
            Console.WriteLine("INFO: Reported path syntax: " + syntax + "; trailing separator: " + trailing);
            bool exists = Directory.Exists(demo);
            Console.WriteLine("INFO: Reported folder exists (standard lookup): " + exists);
            bool native = NativePath.TryResolve(demo, out exact, out directory, out error);
            Console.WriteLine("INFO: Reported folder native metadata: " + native + "; directory: " + directory + "; Win32: " + error);
            bool route = PathPicker.ResolveAction(demo + "\\", false, true, out exact, out navigate, out error);
            Console.WriteLine("INFO: Reported folder Go: " + route + "; navigate: " + navigate + "; Win32: " + error);
            if (!exists) return;
            var items = PathPicker.ReadEntries(demo + "\\", false, out error);
            Console.WriteLine("INFO: Reported folder listing: " + items.Count + "; Win32: " + error);
            if (!route || !navigate || error != 0)
            {
                failures++;
                Console.WriteLine("FAIL: Reported folder exists but cannot be navigated");
            }
        }
        private static int failuresDummy;
    }
}
