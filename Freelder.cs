using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("0.3.4.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.3.4.0")]
[assembly: System.Reflection.AssemblyTitle("Freelder")]
[assembly: System.Reflection.AssemblyProduct("Freelder")]
[assembly: System.Reflection.AssemblyDescription("Windows file and folder lock diagnostics")]
[assembly: System.Reflection.AssemblyInformationalVersion("0.3.4")]

namespace FreelderApp
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Language.Initialize();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly TableLayoutPanel dropPanel;
        private readonly Label dropTitle;
        private readonly Label dropPath;
        private readonly Label statusLabel;
        private readonly ListView resultList;
        private readonly Button freeButton;
        private readonly Button analyzeButton;
        private readonly Button browseButton;
        private readonly Button browseFileButton;
        private readonly BackgroundWorker worker;
        private readonly ContextMenuStrip resultContextMenu;
        private readonly ToolStripMenuItem deleteFileMenuItem;
        private string currentPath;
        private ScanResult lastResult;
        private readonly ProgressBar scanProgress;
        private readonly Button cancelButton;
        private readonly Button reportButton;
        private readonly Label countLabel;
        private CancellationTokenSource scanCancellation;
        private bool closeAfterScan;
        private ScanProgress latestProgress;
        private string reportState;
        private readonly Stopwatch scanClock = new Stopwatch();

        public MainForm()
        {
            SuspendLayout();
            Text = "Freelder 0.3.4";
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            BackColor = Color.FromArgb(246, 247, 249);
            AllowDrop = true;

            var title = new Label();
            title.Text = "FREELDER";
            title.Font = new Font("Segoe UI Semibold", 19F, FontStyle.Bold);
            title.AutoSize = true;

            var languageButton = new Button();
            languageButton.Text = Language.IsEnglish ? "Italiano" : "English";

            languageButton.Click += delegate
            {
                try
                {
                    Language.SavePreference(!Language.IsEnglish);
                    MessageBox.Show(this, Language.Text("Lingua salvata. Chiudi e riapri Freelder per applicarla.", "Language saved. Close and reopen Freelder to apply it."),
                        "Freelder", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Language.Text("Impossibile salvare la lingua: ", "Could not save language: ") + ex.Message,
                        "Freelder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (ArgumentException) { }
            catch (IOException) { }

            var subtitle = new Label();
            subtitle.Text = Language.Text("Scopri cosa blocca file e cartelle e prova a liberarli in sicurezza.", "Find out what locks files and folders and try to release them safely.");
            subtitle.AutoSize = true;
            subtitle.ForeColor = Color.DimGray;

            dropPanel = new TableLayoutPanel();

            dropPanel.BackColor = Color.White;
            dropPanel.BorderStyle = BorderStyle.FixedSingle;
            dropPanel.AllowDrop = true;

            dropTitle = new Label();
            dropTitle.Text = Language.Text("Trascina qui il file o la cartella che vuoi liberare", "Drop the file or folder you want to unlock here");
            dropTitle.Font = new Font("Segoe UI Semibold", 14F, FontStyle.Bold);
            dropTitle.AutoSize = false;

            var dropHint = new Label();
            dropHint.Text = Language.Text("Freelder analizzerà la risorsa e mostrerà i processi che la stanno usando.", "Freelder will scan the item and show the processes using it.");
            dropHint.AutoSize = false;

            dropHint.ForeColor = Color.DimGray;

            dropPath = new Label();
            dropPath.Text = Language.Text("Nessun elemento selezionato", "No item selected");
            dropPath.AutoEllipsis = true;

            dropPath.ForeColor = Color.FromArgb(60, 90, 120);

            browseFileButton = new Button();
            browseFileButton.Text = Language.Text("SFOGLIA FILE…", "BROWSE FILE…");

            browseFileButton.Click += BrowseFileButton_Click;

            browseButton = new Button();
            browseButton.Text = Language.Text("SFOGLIA CARTELLA…", "BROWSE FOLDER…");

            browseButton.Click += BrowseButton_Click;

            statusLabel = new Label();

            statusLabel.Text = Language.Text("Trascina un file o una cartella per iniziare.", "Drop a file or folder to get started.");
            statusLabel.Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold);

            scanProgress = new ProgressBar();

            countLabel = new Label();

            countLabel.Text = Language.Text("File: 0 | Cartelle: 0", "Files: 0 | Folders: 0");

            resultList = new ListView();

            resultList.View = View.Details;
            resultList.FullRowSelect = true;
            resultList.GridLines = true;
            resultList.HideSelection = false;
            resultList.Columns.Add(Language.Text("Processo", "Process"), 180);
            resultList.Columns.Add("PID", 75);
            resultList.Columns.Add(Language.Text("File / risorsa", "File / resource"), 390);
            resultList.Columns.Add(Language.Text("Stato", "Status"), 180);

            resultContextMenu = new ContextMenuStrip();
            deleteFileMenuItem = new ToolStripMenuItem(Language.Text("Elimina file", "Delete file"));
            deleteFileMenuItem.Click += DeleteSelectedFile_Click;
            resultContextMenu.Items.Add(deleteFileMenuItem);
            resultContextMenu.Opening += ResultContextMenu_Opening;
            resultList.ContextMenuStrip = resultContextMenu;
            resultList.MouseDown += ResultList_MouseDown;

            analyzeButton = new Button();
            analyzeButton.Text = Language.Text("ANALIZZA DI NUOVO", "SCAN AGAIN");

            analyzeButton.Enabled = false;
            analyzeButton.Click += delegate { StartAnalysis(); };

            freeButton = new Button();
            freeButton.Text = Language.Text("LIBERA!", "UNLOCK!");

            freeButton.Enabled = false;
            freeButton.Font = new Font("Segoe UI Semibold", 11F, FontStyle.Bold);
            freeButton.Click += FreeButton_Click;

            cancelButton = new Button();
            cancelButton.Text = Language.Text("INTERROMPI", "CANCEL");

            cancelButton.Enabled = false;
            cancelButton.Click += delegate { RequestCancel(); };

            reportButton = new Button();
            reportButton.Text = "REPORT";

            reportButton.Enabled = false;
            reportButton.Click += ExportReport;

            AutoScaleMode = AutoScaleMode.Font;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            MinimumSize = new Size(Math.Min(760, area.Width), Math.Min(540, area.Height));
            Size = new Size(Math.Min(940, area.Width), Math.Min(660, area.Height));
            var shell = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 1, RowCount = 8 };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 8; i++) shell.RowStyles.Add(new RowStyle(i == 6 ? SizeType.Percent : SizeType.AutoSize, i == 6 ? 100F : 0F));
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            title.Dock = DockStyle.Fill; title.Margin = new Padding(0, 0, 8, 0);
            FitButton(languageButton, 110, 34);
            header.Controls.Add(title, 0, 0); header.Controls.Add(languageButton, 1, 0);
            subtitle.Dock = DockStyle.Fill; subtitle.Margin = new Padding(0, 2, 0, 8);
            dropPanel.Padding = new Padding(12); dropPanel.ColumnCount = 1; dropPanel.RowCount = 4;
            dropPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 4; i++) dropPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            dropPanel.AutoSize = true; dropPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink; dropPanel.Dock = DockStyle.Fill; dropPanel.Margin = new Padding(0, 0, 0, 8);
            dropTitle.AutoSize = true; dropTitle.Dock = DockStyle.Fill; dropTitle.Margin = new Padding(0, 0, 0, 4);
            dropHint.AutoSize = true; dropHint.Dock = DockStyle.Fill; dropHint.Margin = new Padding(0, 0, 0, 4);
            var browse = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = new Padding(0) };
            FitButton(browseFileButton, 140, 34); FitButton(browseButton, 160, 34);
            browse.Controls.Add(browseButton); browse.Controls.Add(browseFileButton);
            dropPath.AutoSize = false; dropPath.Dock = DockStyle.Fill; dropPath.Height = 22; dropPath.Margin = new Padding(0, 4, 0, 0);
            dropPanel.Controls.Add(dropTitle, 0, 0); dropPanel.Controls.Add(dropHint, 0, 1); dropPanel.Controls.Add(browse, 0, 2); dropPanel.Controls.Add(dropPath, 0, 3);
            statusLabel.Dock = DockStyle.Fill; statusLabel.Height = 44; statusLabel.Margin = new Padding(0, 0, 0, 4);
            scanProgress.Dock = DockStyle.Fill; scanProgress.Height = 16; scanProgress.Margin = new Padding(0, 0, 0, 4);
            countLabel.Dock = DockStyle.Fill; countLabel.Height = 20; countLabel.Margin = new Padding(0, 0, 0, 4);
            resultList.Dock = DockStyle.Fill; resultList.Margin = new Padding(0, 0, 0, 8);
            var actions = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F)); actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var leftActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0) };
            FitButton(analyzeButton, 150, 38); FitButton(cancelButton, 110, 38); FitButton(reportButton, 95, 38); FitButton(freeButton, 148, 42);
            leftActions.Controls.Add(analyzeButton); leftActions.Controls.Add(cancelButton); leftActions.Controls.Add(reportButton);
            actions.Controls.Add(leftActions, 0, 0); actions.Controls.Add(freeButton, 1, 0);
            shell.Controls.Add(header, 0, 0); shell.Controls.Add(subtitle, 0, 1); shell.Controls.Add(dropPanel, 0, 2); shell.Controls.Add(statusLabel, 0, 3); shell.Controls.Add(scanProgress, 0, 4); shell.Controls.Add(countLabel, 0, 5); shell.Controls.Add(resultList, 0, 6); shell.Controls.Add(actions, 0, 7);
            Controls.Add(shell);
            ResumeLayout(true);
            worker = new BackgroundWorker();
            worker.WorkerReportsProgress = true;
            worker.ProgressChanged += Worker_ProgressChanged;
            worker.DoWork += Worker_DoWork;
            FormClosing += MainForm_FormClosing;
            worker.RunWorkerCompleted += Worker_RunWorkerCompleted;
            EnableDropOnControlTree(this);
            Shown += delegate { FitToScreen(this); };
        }

        internal static void FitToScreen(Form form)
        {
            Rectangle area = Screen.FromControl(form).WorkingArea;
            form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, area.Width), Math.Min(form.MinimumSize.Height, area.Height));
            form.Size = new Size(Math.Min(form.Width, area.Width), Math.Min(form.Height, area.Height));
            form.Location = new Point(Math.Max(area.Left, Math.Min(form.Left, area.Right - form.Width)), Math.Max(area.Top, Math.Min(form.Top, area.Bottom - form.Height)));
        }

        private static void FitButton(Button button, int width, int height)
        {
            button.Dock = DockStyle.None;
            button.Anchor = AnchorStyles.None;
            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.MinimumSize = new Size(width, height);
            button.Padding = new Padding(6, 3, 6, 3);
            button.Margin = new Padding(3);
        }

        private void EnableDropOnControlTree(Control root)
        {
            if (root == null) return;

            root.AllowDrop = true;
            root.DragEnter -= OnDragEnter;
            root.DragDrop -= OnDragDrop;
            root.DragEnter += OnDragEnter;
            root.DragDrop += OnDragDrop;

            foreach (Control child in root.Controls)
                EnableDropOnControlTree(child);
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (!worker.IsBusy && e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var paths = e.Data.GetData(DataFormats.FileDrop) as string[];

                if (paths != null && paths.Length > 0 && !String.IsNullOrWhiteSpace(paths[0]))
                {
                    e.Effect = DragDropEffects.Copy;
                    return;
                }
            }
            e.Effect = DragDropEffects.None;
        }

        private void BrowseFileButton_Click(object sender, EventArgs e)
        {
            if (worker.IsBusy) return;
            using (var dialog = new PathPicker(false))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                currentPath = dialog.SelectedPath;
                dropPath.Text = NativePath.ToDisplayPath(currentPath);
                StartAnalysis();
            }
        }

        private void BrowseButton_Click(object sender, EventArgs e)
        {
            if (worker.IsBusy) return;
            using (var dialog = new PathPicker(true))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                currentPath = dialog.SelectedPath;
                dropPath.Text = NativePath.ToDisplayPath(currentPath);
                StartAnalysis();
            }
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            if (worker.IsBusy || e.Data == null) return;
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0 || String.IsNullOrWhiteSpace(paths[0])) return;

            currentPath = paths[0];
            dropPath.Text = currentPath;
            StartAnalysis();
        }

        private void StartAnalysis()
        {
            if (String.IsNullOrWhiteSpace(currentPath)) return;
            if (worker.IsBusy) return;

            resultList.Items.Clear();
            lastResult = null;
            latestProgress = null;
            reportState = null;
            freeButton.Enabled = false;
            analyzeButton.Enabled = false;
            browseButton.Enabled = browseFileButton.Enabled = false;
            reportButton.Enabled = false;
            cancelButton.Enabled = true;
            scanProgress.Value = 0;
            scanProgress.Style = ProgressBarStyle.Marquee;
            countLabel.Text = Language.Text("File: 0 | Cartelle: 0", "Files: 0 | Folders: 0");
            statusLabel.Text = Language.Text("Analisi in corso…", "Scanning…");
            scanCancellation = new CancellationTokenSource();
            scanClock.Restart();
            worker.RunWorkerAsync(new ScanRequest(currentPath, scanCancellation.Token));
        }

        private void RequestCancel()
        {
            if (scanCancellation == null) return;
            scanCancellation.Cancel();
            cancelButton.Enabled = false;
            statusLabel.Text = Language.Text("Interruzione richiesta… attendo la fine della chiamata Windows in corso.", "Cancellation requested… waiting for the current Windows call to finish.");
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (!worker.IsBusy || e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing) return;
            e.Cancel = true;
            closeAfterScan = true;
            RequestCancel();
        }

        private void Worker_DoWork(object sender, DoWorkEventArgs e)
        {
            var request = (ScanRequest)e.Argument;
            try
            {
                e.Result = TargetScanner.Scan(request.Path, request.Token,
                    delegate(ScanProgress progress) { worker.ReportProgress(0, progress); });
            }
            catch (OperationCanceledException) { e.Cancel = true; }
        }

        private void DisplayProgress(ScanProgress progress)
        {
            latestProgress = progress;
            countLabel.Text = Language.Text("File: ", "Files: ") + progress.Files + Language.Text(" | Cartelle: ", " | Folders: ") + progress.Directories +
                Language.Text(" | Blocchi: ", " | Locks: ") + progress.Locked + Language.Text(" | Saltati: ", " | Skipped: ") + progress.Skipped + Language.Text(" | Non verificati: ", " | Unverified: ") + progress.Unverified;
            scanProgress.Style = progress.Percent < 0 ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
            if (progress.Percent >= 0) scanProgress.Value = progress.Percent;
        }

        private void Worker_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            if (scanCancellation == null) return;
            DisplayProgress((ScanProgress)e.UserState);
        }

        private void Worker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            bool cancelled = scanCancellation.IsCancellationRequested || e.Cancelled;
            scanCancellation.Dispose();
            scanCancellation = null;
            scanClock.Stop();
            cancelButton.Enabled = false;
            browseButton.Enabled = browseFileButton.Enabled = true;
            analyzeButton.Enabled = true;
            reportButton.Enabled = true;
            scanProgress.Style = ProgressBarStyle.Blocks;
            scanProgress.Value = 0;
            if (closeAfterScan) { Close(); return; }
            if (cancelled)
            {
                reportState = Language.Text("Annullata; conteggi parziali (ultimo aggiornamento).", "Cancelled; partial counts (last update).");
                statusLabel.Text = Language.Text("Analisi interrotta. Nessuna azione disponibile; ripetere l'analisi.", "Scan cancelled. No actions available; scan again.");
                resultList.Items.Clear();
                lastResult = null;
                return;
            }
            if (e.Error != null)
            {
                reportState = Language.Text("Errore: ", "Error: ") + e.Error.Message;
                statusLabel.Text = Language.Text("Errore durante l'analisi.", "Scan failed.");
                MessageBox.Show(this, e.Error.Message, "Freelder", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            lastResult = e.Result as ScanResult;
            if (lastResult == null) { reportState = Language.Text("Risultato assente", "No result"); return; }
            if (lastResult.ResolveError != 0)
            {
                reportState = Language.Text("Percorso non verificabile: ", "Path could not be verified: ") + lastResult.ResolveError;
                var ghostRow = new ListViewItem("—");
                ghostRow.SubItems.Add("—");
                ghostRow.SubItems.Add(NativePath.ToDisplayPath(currentPath));
                ghostRow.SubItems.Add(Language.Text("FILE FANTASMA / nome anomalo", "GHOST FILE / unusual name"));
                ghostRow.ForeColor = Color.DarkOrange;
                ghostRow.Tag = new DeleteRowTarget(currentPath, false, true);
                resultList.Items.Add(ghostRow);
                statusLabel.Text = Language.Text("⚠ Percorso non verificabile (errore ", "⚠ Path could not be verified (error ") + lastResult.ResolveError + Language.Text("). Tasto destro: verifica file fantasma.", "). Right-click to check ghost file.");
                lastResult = null;
                return;
            }
            currentPath = lastResult.TargetPath;
            dropPath.Text = NativePath.ToDisplayPath(currentPath);
            DisplayProgress(new ScanProgress(lastResult, 100));
            reportState = Language.Text("Completata", "Completed") + lastResult.ScanWarning;
            resultList.BeginUpdate();
            try
            {
                foreach (var item in lastResult.Items)
                {
                    bool rowIsDirectory = item.IsDirectory;
                    string rowPath = item.ResourcePath;

                    var row = new ListViewItem(item.ProcessDisplay);
                    row.SubItems.Add(item.ProcessId > 0 ? item.ProcessId.ToString() : "—");
                    row.SubItems.Add(NativePath.ToDisplayPath(rowPath));
                    row.SubItems.Add(item.SafetyText);
                    if (!rowIsDirectory && item.Identity == null) row.SubItems[3].Text += Language.Text(" / file non verificato", " / unverified file");
                    if (item.IsProtected)
                        row.ForeColor = Color.DarkRed;

                    row.Tag = new DeleteRowTarget(rowPath, rowIsDirectory, false, item.Identity);
                    resultList.Items.Add(row);
                }
            }
            finally { resultList.EndUpdate(); }

            if (!lastResult.TargetIsDirectory && resultList.Items.Count == 0)
            {
                string stateText = Language.Text("Pronto da eliminare", "Ready to delete");
                if (lastResult.RootDeleteState == DeleteProbeState.AccessDenied) stateText = Language.Text("Accesso negato", "Access denied");
                else if (lastResult.RootDeleteState == DeleteProbeState.OtherError) stateText = Language.Text("Errore ", "Error ") + lastResult.RootDeleteError;
                else if (lastResult.RootDeleteState == DeleteProbeState.SharingViolation) stateText = Language.Text("Bloccato", "Locked");

                var targetRow = new ListViewItem("—");
                targetRow.SubItems.Add("—");
                targetRow.SubItems.Add(NativePath.ToDisplayPath(lastResult.TargetPath));
                targetRow.SubItems.Add(stateText + (lastResult.RootIdentity == null ? Language.Text(" / identità non verificata", " / unverified identity") : ""));
                targetRow.Tag = new DeleteRowTarget(lastResult.TargetPath, false, false, lastResult.RootIdentity);
                resultList.Items.Add(targetRow);
            }

            if (lastResult.LockedResourceCount == 0)
            {
                if (lastResult.SkippedPathCount > 0 || lastResult.UnverifiedPathCount > 0)
                {
                    freeButton.Enabled = false;
                    statusLabel.Text = Language.Text("⚠ Analisi incompleta: ", "⚠ Incomplete scan: ") + lastResult.SkippedPathCount + Language.Text(" percorsi saltati, ", " paths skipped, ") + lastResult.UnverifiedPathCount + Language.Text(" accessi non verificati.", " access checks unverified.");
                    return;
                }
                freeButton.Enabled = false;

                if (lastResult.RootDeleteState == DeleteProbeState.Ready)
                {
                    statusLabel.Text = Language.Text("✓ Nessun blocco rilevato. Accesso DELETE verificato; l'eliminazione non è garantita.", "✓ No lock detected. DELETE access verified; deletion is not guaranteed.");
                }
                else if (lastResult.RootDeleteState == DeleteProbeState.AccessDenied)
                {
                    statusLabel.Text = "⚠ " + (lastResult.TargetIsDirectory ? Language.Text("La cartella NON è libera", "The folder is NOT unlocked") : Language.Text("Il file NON è libero", "The file is NOT unlocked")) +
                        Language.Text(": Windows nega l'accesso di cancellazione (errore ", ": Windows denies delete access (error ") +
                        lastResult.RootDeleteError + Language.Text("). Controlla permessi/proprietario, attributi o avvia Freelder come amministratore.", "). Check permissions, ownership and attributes, or run Freelder as administrator.");
                }
                else
                {
                    statusLabel.Text = "⚠ " + (lastResult.TargetIsDirectory ? Language.Text("La cartella NON è stata confermata come cancellabile", "The folder could NOT be verified as deletable") : Language.Text("Il file NON è stato confermato come cancellabile", "The file could NOT be verified as deletable")) +
                        Language.Text(". Windows restituisce errore ", ". Windows reported error ") +
                        lastResult.RootDeleteError + ".";
                }
                return;
            }

            if (lastResult.ProcessCount == 0)
            {
                statusLabel.Text = Language.Text("⚠ Risorsa occupata; processo non identificato.", "⚠ Resource in use; process not identified.") + lastResult.ScanWarning;
                freeButton.Enabled = false;
                return;
            }

            if (lastResult.HasProtectedProcesses)
            {
                statusLabel.Text = Language.Text("⚠ Uno o più blocchi appartengono a processi protetti: Freelder non li terminerà.", "⚠ One or more locks belong to protected processes: Freelder will not terminate them.");
            }
            else
            {
                statusLabel.Text = "⚠ " + (lastResult.TargetIsDirectory ? Language.Text("Cartella bloccata: ", "Folder locked: ") : Language.Text("File bloccato: ", "File locked: ")) + lastResult.ProcessCount + Language.Text(" processo/i rilevato/i.", " process(es) detected.");
            }

            statusLabel.Text += lastResult.ScanWarning;
            freeButton.Enabled = lastResult.HasReleasableProcesses;
        }

        private void ExportReport(object sender, EventArgs e)
        {
            if (worker.IsBusy || reportState == null) return;
            if (MessageBox.Show(this, Language.Text("Il report contiene percorsi locali e nomi dei processi. Verrà salvato sul Desktop, senza invio online. Continuare?", "The report contains local paths and process names. It will be saved to the desktop without uploading anything. Continue?"), "Freelder - report", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (String.IsNullOrEmpty(desktop) || !Directory.Exists(desktop)) throw new IOException(Language.Text("Desktop non disponibile.", "Desktop unavailable."));
                string path = Path.Combine(desktop, "Freelder-Report-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".txt");
                string content = ScanReport.Format(currentPath, reportState, statusLabel.Text, latestProgress, lastResult, scanClock.Elapsed);
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(true))) writer.Write(content);
                MessageBox.Show(this, Language.Text("Report salvato:\r\n", "Report saved:\r\n") + path, "Freelder", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, Language.Text("Impossibile salvare il report: ", "Could not save report: ") + ex.Message, "Freelder", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void ResultList_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            var item = resultList.GetItemAt(e.X, e.Y);
            if (item == null) return;
            resultList.SelectedItems.Clear();
            item.Selected = true;
            item.Focused = true;
        }

        private void ResultContextMenu_Opening(object sender, CancelEventArgs e)
        {
            DeleteRowTarget target = GetSelectedDeleteTarget();
            deleteFileMenuItem.Enabled = !worker.IsBusy && target != null && !target.IsDirectory;
            deleteFileMenuItem.Text = target != null && target.IsGhost ? Language.Text("Verifica file fantasma", "Check ghost file") : Language.Text("Elimina file", "Delete file");
            if (target == null || target.IsDirectory)
                e.Cancel = true;
        }

        private DeleteRowTarget GetSelectedDeleteTarget()
        {
            if (resultList.SelectedItems.Count == 0) return null;
            return resultList.SelectedItems[0].Tag as DeleteRowTarget;
        }

        private void DeleteSelectedFile_Click(object sender, EventArgs e)
        {
            DeleteRowTarget target = GetSelectedDeleteTarget();
            if (worker.IsBusy || target == null || target.IsDirectory) return;

            string displayPath = NativePath.ToDisplayPath(target.Path);
            int error;
            if (target.IsGhost)
            {

                if (NativeFileDelete.RefreshMissing(target.Path, out error))
                    statusLabel.Text = Language.Text("✓ Percorso assente. Aggiornamento di Explorer richiesto.", "✓ Path missing. Explorer refresh requested.");
                else
                    statusLabel.Text = Language.Text("⚠ Percorso non confermato come assente (errore ", "⚠ Path not confirmed missing (error ") + error + Language.Text("). Ripetere l'analisi.", "). Scan again.");
                return;
            }

            using (var pending = NativeFileDelete.OpenVerified(target, out error))
            {
                if (pending == null)
                {
                    MessageBox.Show(this, Language.Text("File non verificato o modificato dopo l'analisi. Nessuna eliminazione.\r\nErrore Win32: ", "File unverified or changed since scanning. Nothing deleted.\r\nWin32 error: ") + error + Language.Text("\r\nRipetere l'analisi.", "\r\nScan again."), "Freelder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DialogResult answer = MessageBox.Show(this,
                    Language.Text("Eliminare definitivamente questo file? Non verrà spostato nel cestino.\r\n\r\n", "Permanently delete this file? It will not be moved to the Recycle Bin.\r\n\r\n") + displayPath,
                    Language.Text("Freelder - elimina file", "Freelder - delete file"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) return;
                if (!pending.MarkForDeletion(out error))
                {
                    MessageBox.Show(this, Language.Text("Eliminazione non riuscita. Errore Win32: ", "Deletion failed. Win32 error: ") + error +
                        Language.Text("\r\nNessun attributo modificato. Se il file è in uso, liberarlo e ripetere l'analisi.", "\r\nNo attributes changed. If the file is in use, unlock it and scan again."),
                        "Freelder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            NativeFileDelete.NotifyExplorer(target.Path);
            reportButton.Enabled = false;
            reportState = null;

            resultList.Items.Clear();
            lastResult = null;
            freeButton.Enabled = false;
            string resolved;
            bool directory;
            int checkError;
            if (!NativePath.TryResolve(target.Path, out resolved, out directory, out checkError) && (checkError == 2 || checkError == 3))
                statusLabel.Text = Language.Text("✓ File non più presente: ", "✓ File no longer present: ") + displayPath;
            else
                statusLabel.Text = Language.Text("Richiesta di eliminazione accettata. Ripetere l'analisi per verificarne l'esito.", "Deletion request accepted. Scan again to verify the result.");
            analyzeButton.Enabled = true;
        }

        private void FreeButton_Click(object sender, EventArgs e)
        {
            if (worker.IsBusy || lastResult == null || !lastResult.HasReleasableProcesses) return;

            var releasable = lastResult.GetUniqueReleasableProcesses();
            if (releasable.Count == 0) return;

            var names = new StringBuilder();
            foreach (var p in releasable)
                names.AppendLine("• " + p.ProcessName + " (PID " + p.ProcessId + ")");

            string targetLabel = lastResult.TargetIsDirectory ? Language.Text("la cartella", "the folder") : Language.Text("il file", "the file");
            var firstQuestion = MessageBox.Show(
                this,
                Language.Text("Freelder proverà prima a chiudere normalmente questi processi per liberare ", "Freelder will first try to close these processes normally to unlock ") + targetLabel + ":\r\n\r\n" + names +
                Language.Text("\r\nSalva prima eventuali lavori aperti nelle applicazioni indicate. Continuare?", "\r\nSave any open work in these applications first. Continue?"),
                Language.Text("Libera", "Unlock"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

            if (firstQuestion != DialogResult.Yes) return;

            var stillRunning = new List<LockItem>();
            bool explorerWasClosed = false;
            var refused = new List<string>();

            foreach (var item in releasable)
            {
                try
                {
                    using (var process = Process.GetProcessById(item.ProcessId))
                    {
                        string reason;
                        if (!SafetyRules.VerifyProcess(process, item, out reason))
                        {
                            refused.Add(item.ProcessName + " (" + item.ProcessId + "): " + reason);
                            continue;
                        }
                        string pname = SafeProcessName(process);
                        if (String.Equals(pname, "explorer", StringComparison.OrdinalIgnoreCase))
                        {

                            stillRunning.Add(item);
                            continue;
                        }

                        bool requestedClose = false;
                        try { requestedClose = process.CloseMainWindow(); } catch { }
                        if (requestedClose)
                        {
                            try { process.WaitForExit(2500); } catch { }
                        }

                        try
                        {
                            if (!process.HasExited)
                                stillRunning.Add(item);
                        }
                        catch
                        {
                            stillRunning.Add(item);
                        }
                    }
                }
                catch (ArgumentException)
                {

                }
                catch (Exception ex)
                {
                    refused.Add(item.ProcessName + ": " + ex.Message);
                }
            }

            if (stillRunning.Count > 0)
            {
                var forceNames = new StringBuilder();
                foreach (var p in stillRunning)
                    forceNames.AppendLine("• " + p.ProcessName + " (PID " + p.ProcessId + ")");

                string adminHint = IsAdministrator() ? "" :
                    Language.Text("\r\nSe Windows rifiuta l'operazione, prova ad avviare Freelder con 'Esegui come amministratore'.", "\r\nIf Windows denies the operation, try running Freelder as administrator.");

                var forceQuestion = MessageBox.Show(
                    this,
                    Language.Text("Questi processi sono ancora in esecuzione dopo il tentativo di liberare ", "These processes are still running after trying to unlock ") + targetLabel + ":\r\n\r\n" + forceNames +
                    Language.Text("\r\nVuoi terminarli forzatamente? I dati non salvati in quei programmi potrebbero andare persi.", "\r\nForce these processes to terminate? Unsaved work in those programs may be lost.") + adminHint,
                    Language.Text("Terminazione forzata", "Force termination"),
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2);

                if (forceQuestion == DialogResult.Yes)
                {
                    foreach (var item in stillRunning)
                    {
                        if (item.IsProtected) continue;
                        try
                        {
                            using (var process = Process.GetProcessById(item.ProcessId))
                            {
                                string reason;
                                if (!SafetyRules.VerifyProcess(process, item, out reason))
                                {
                                    refused.Add(item.ProcessName + " (" + item.ProcessId + "): " + reason);
                                    continue;
                                }
                                if (!TargetScanner.StillReportsLock(lastResult, item))
                                {
                                    refused.Add(item.ProcessName + " (" + item.ProcessId + Language.Text("): blocco non più confermato", "): lock no longer confirmed"));
                                    continue;
                                }
                                string pname = SafeProcessName(process);
                                SafetyRules.TerminateVerified(process, item);
                                if (String.Equals(pname, "explorer", StringComparison.OrdinalIgnoreCase))
                                    explorerWasClosed = true;
                                try { process.WaitForExit(2000); } catch { }
                            }
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(
                                this,
                                Language.Text("Non sono riuscito a terminare ", "Could not terminate ") + item.ProcessName + " (PID " + item.ProcessId + ").\r\n\r\n" + ex.Message +
                                (IsAdministrator() ? "" : Language.Text("\r\n\r\nProva ad avviare Freelder come amministratore.", "\r\n\r\nTry running Freelder as administrator.")),
                                "Freelder",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);
                        }
                    }
                }
            }

            if (explorerWasClosed)
            {
                try { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")); } catch { }
                Thread.Sleep(500);
            }

            if (refused.Count > 0)
                MessageBox.Show(this, Language.Text("Processi non toccati:\r\n", "Processes left unchanged:\r\n") + String.Join("\r\n", refused.ToArray()), "Freelder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            StartAnalysis();
        }

        private static string SafeProcessName(Process p)
        {
            try { return p.ProcessName; }
            catch { return Language.Text("processo", "process"); }
        }

        private static bool IsAdministrator()
        {
            try
            {
                var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    internal sealed class DeleteRowTarget
    {
        public readonly string Path;
        public readonly bool IsDirectory;
        public readonly bool IsGhost;
        public readonly FileIdentity Identity;

        public DeleteRowTarget(string path, bool isDirectory, bool isGhost) : this(path, isDirectory, isGhost, null) { }

        public DeleteRowTarget(string path, bool isDirectory, bool isGhost, FileIdentity identity)
        {
            Path = path;
            IsDirectory = isDirectory;
            IsGhost = isGhost;
            Identity = identity;
        }
    }

    internal sealed class FileIdentity
    {
        public uint Volume, IndexHigh, IndexLow, CreationHigh, CreationLow;
        public bool Matches(FileIdentity other)
        {
            return other != null && Volume == other.Volume && IndexHigh == other.IndexHigh &&
                IndexLow == other.IndexLow && CreationHigh == other.CreationHigh && CreationLow == other.CreationLow;
        }
    }

    internal static class NativeFileDelete
    {
        private const uint DELETE = 0x10000, READ_ATTRIBUTES = 0x80;
        private const uint SHARE_ALL = 7, SHARE_READ_WRITE = 3;
        private const uint OPEN_EXISTING = 3, OPEN_REPARSE_POINT = 0x00200000, BACKUP_SEMANTICS = 0x02000000;
        private const uint DIRECTORY = 0x10, READONLY = 1;
        private const int FileDispositionInfo = 4, FileDispositionInfoEx = 21;
        private static readonly IntPtr InvalidHandle = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        private struct ByHandleFileInformation
        {
            public uint Attributes, CreationLow, CreationHigh, AccessLow, AccessHigh, WriteLow, WriteHigh;
            public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandle(IntPtr handle, out ByHandleFileInformation info);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetFileInformationByHandle(IntPtr handle, int infoClass, ref uint info, uint size);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern void SHChangeNotify(uint eventId, uint flags, string item, IntPtr unused);

        private static FileIdentity FromInfo(ByHandleFileInformation info)
        {
            if ((info.Attributes & DIRECTORY) != 0 || (info.IndexHigh == 0 && info.IndexLow == 0)) return null;
            return new FileIdentity { Volume = info.Volume, IndexHigh = info.IndexHigh, IndexLow = info.IndexLow,
                CreationHigh = info.CreationHigh, CreationLow = info.CreationLow };
        }

        public static FileIdentity ReadIdentity(string path)
        {
            string exact;
            if (!NativePath.TryExactPath(path, out exact)) return null;
            IntPtr h = CreateFile(exact, READ_ATTRIBUTES, SHARE_ALL, IntPtr.Zero, OPEN_EXISTING, OPEN_REPARSE_POINT | BACKUP_SEMANTICS, IntPtr.Zero);
            if (h == InvalidHandle) return null;
            try
            {
                ByHandleFileInformation info;
                return GetFileInformationByHandle(h, out info) ? FromInfo(info) : null;
            }
            finally { CloseHandle(h); }
        }

        public static PendingDelete OpenVerified(DeleteRowTarget target, out int error)
        {
            error = 123;
            string exact;
            if (target == null || target.IsDirectory || target.IsGhost || target.Identity == null || !NativePath.TryExactPath(target.Path, out exact)) return null;

            IntPtr h = CreateFile(exact, DELETE | READ_ATTRIBUTES, SHARE_READ_WRITE, IntPtr.Zero, OPEN_EXISTING, OPEN_REPARSE_POINT | BACKUP_SEMANTICS, IntPtr.Zero);
            if (h == InvalidHandle) { error = Marshal.GetLastWin32Error(); return null; }
            bool transferred = false;
            try
            {
                ByHandleFileInformation info;
                if (!GetFileInformationByHandle(h, out info)) { error = Marshal.GetLastWin32Error(); return null; }
                if (!target.Identity.Matches(FromInfo(info))) { error = 1168; return null; }
                var pending = new PendingDelete(h, (info.Attributes & READONLY) != 0);
                transferred = true;
                error = 0;
                return pending;
            }
            finally { if (!transferred) CloseHandle(h); }
        }

        internal sealed class PendingDelete : IDisposable
        {
            private IntPtr handle;
            private readonly bool readOnly;
            internal PendingDelete(IntPtr h, bool isReadOnly) { handle = h; readOnly = isReadOnly; }
            public bool MarkForDeletion(out int error)
            {
                error = 6;
                if (handle == IntPtr.Zero) return false;

                uint disposition = readOnly ? 0x11u : 1u;
                if (SetFileInformationByHandle(handle, readOnly ? FileDispositionInfoEx : FileDispositionInfo, ref disposition, readOnly ? 4u : 1u))
                { error = 0; return true; }
                error = Marshal.GetLastWin32Error();
                return false;
            }
            public void Dispose()
            {
                if (handle != IntPtr.Zero) { CloseHandle(handle); handle = IntPtr.Zero; }
            }
        }

        public static bool RefreshMissing(string path, out int error)
        {
            string resolved;
            bool directory;
            if (NativePath.TryResolve(path, out resolved, out directory, out error)) { error = 183; return false; }
            if (error != 2 && error != 3) return false;
            NotifyExplorer(path);
            return true;
        }

        public static void NotifyExplorer(string rawPath)
        {

            try
            {
                string display = NativePath.ToDisplayPath(rawPath);
                int slash = display.LastIndexOf('\\');
                if (slash < 0) return;
                string parent = display.Substring(0, slash + 1);
                SHChangeNotify(0x00001000, 0x0005, parent, IntPtr.Zero);
            }
            catch { }
        }
    }

    internal sealed class PathPicker : Form
    {
        private readonly bool foldersOnly;
        private readonly TextBox pathBox;
        private readonly ListView entries;
        private readonly Label status;
        private readonly Button selectButton;
        private readonly Button upButton;
        private readonly Button goButton;
        private readonly Button drivesButton;
        private string directory;
        private bool updating;
        private bool closing;
        private readonly BackgroundWorker loader = new BackgroundWorker();
        private string pendingDirectory;
        private bool pendingDrives;
        public string SelectedPath { get; private set; }

        private sealed class Listing
        {
            public readonly List<NativePath.Entry> Items = new List<NativePath.Entry>();
            public int Error;
        }

        internal static bool TryPrepareInput(string raw, out string exact, out string display, out bool trailingSeparator)
        {
            exact = null;
            display = null;
            trailingSeparator = false;
            if (String.IsNullOrEmpty(raw)) return false;
            string input = raw.Trim('\r', '\n', '\t');
            if (input.Length >= 2 && input[0] == '"' && input[input.Length - 1] == '"')
                input = input.Substring(1, input.Length - 2);
            string candidate = NativePath.ToDisplayPath(input);
            if (String.IsNullOrEmpty(candidate)) return false;
            if (input.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase) &&
                !input.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase) &&
                !(input.Length >= 7 && input[5] == ':' && input[6] == '\\')) return false;
            bool driveRoot = candidate.Length == 3 && candidate[1] == ':' && candidate[2] == '\\';
            trailingSeparator = !driveRoot && candidate.EndsWith("\\", StringComparison.Ordinal);
            if (trailingSeparator)
            {
                if (candidate.EndsWith("\\\\", StringComparison.Ordinal)) return false;
                input = input.Substring(0, input.Length - 1);
            }
            foreach (char c in input) if (Char.IsControl(c)) return false;
            if (!NativePath.TryExactPath(input, out exact)) return false;
            display = NativePath.ToDisplayPath(exact);
            return true;
        }

        internal static bool IsOrdinaryPath(string display)
        {
            if (String.IsNullOrEmpty(display) || display.Length >= 248) return false;
            string tail = display.StartsWith(@"\\", StringComparison.Ordinal) ? display.Substring(2) : display.Substring(3);
            foreach (string part in tail.Split('\\'))
            {
                if (part.Length == 0) continue;
                if (part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal)) return false;
                string name = part.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
                if (name == "CON" || name == "PRN" || name == "AUX" || name == "NUL" || name == "CONIN$" || name == "CONOUT$") return false;
                if (name.Length == 4 && (name.StartsWith("COM", StringComparison.Ordinal) || name.StartsWith("LPT", StringComparison.Ordinal)) &&
                    "0123456789¹²³".IndexOf(name[3]) >= 0) return false;
            }
            return true;
        }

        internal static bool TryResolveInput(string raw, out string exact, out bool isDirectory, out int error)
        {
            isDirectory = false;
            error = 123;
            string display;
            bool trailingSeparator;
            if (!TryPrepareInput(raw, out exact, out display, out trailingSeparator)) return false;
            bool found = false;
            if (IsOrdinaryPath(display))
            {
                try
                {
                    isDirectory = (File.GetAttributes(display) & FileAttributes.Directory) != 0;
                    found = true;
                    error = 0;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
                catch (NotSupportedException) { }
            }
            if (!found)
            {
                string resolved;
                if (!NativePath.TryResolve(exact, out resolved, out isDirectory, out error)) return false;
                exact = resolved;
            }
            if (trailingSeparator && !isDirectory)
            {
                exact = null;
                error = 267;
                return false;
            }
            return true;
        }

        internal static bool ResolveAction(string raw, bool folders, bool go, out string exact, out bool navigate, out int error)
        {
            navigate = false;
            bool isDirectory;
            if (!TryResolveInput(raw, out exact, out isDirectory, out error))
            {
                string display;
                bool trailingSeparator;
                return !folders && (error == 5 || error == 32 || error == 33) &&
                    TryPrepareInput(raw, out exact, out display, out trailingSeparator) && !trailingSeparator;
            }
            if (isDirectory && (go || !folders)) { navigate = true; return true; }
            if (isDirectory == folders) return true;
            error = 267;
            return false;
        }

        internal static bool TrySelect(string raw, bool folders, out string exact, out int error)
        {
            bool navigate;
            if (!ResolveAction(raw, folders, false, out exact, out navigate, out error)) return false;
            if (!navigate) return true;
            error = 267;
            return false;
        }

        internal static string ParentOf(string path)
        {
            string display = NativePath.ToDisplayPath(path);
            if (String.IsNullOrEmpty(display)) return null;
            display = display.TrimEnd('\\');
            if (display.StartsWith(@"\\", StringComparison.Ordinal))
            {
                int first = display.IndexOf('\\', 2);
                if (first < 0 || display.IndexOf('\\', first + 1) < 0) return null;
            }
            int last = display.LastIndexOf('\\');
            if (last < 0) return null;
            return last == 2 && display[1] == ':' ? display.Substring(0, 3) : display.Substring(0, last);
        }

        internal static List<NativePath.Entry> ReadEntries(string path, bool folders, out int error)
        {
            var items = new List<NativePath.Entry>();
            string exact;
            bool isDirectory;
            if (!TryResolveInput(path, out exact, out isDirectory, out error)) return items;
            if (!isDirectory) { error = 267; return items; }
            Action<NativePath.Entry> add = delegate(NativePath.Entry entry)
            {
                if (!folders || entry.IsDirectory) items.Add(entry);
            };
            string display = NativePath.ToDisplayPath(exact);
            bool ordinary = IsOrdinaryPath(display);
            error = NativePath.Enumerate(ordinary ? display : exact, CancellationToken.None, add);
            if (error == 123 && items.Count == 0 && ordinary)
                error = NativePath.Enumerate(exact, CancellationToken.None, add);
            items.Sort(delegate(NativePath.Entry a, NativePath.Entry b)
            {
                if (a.IsDirectory != b.IsDirectory) return a.IsDirectory ? -1 : 1;
                return StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
            });
            return items;
        }

        public PathPicker(bool folders) : this(folders, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)) { }

        internal PathPicker(bool folders, string initialDirectory)
        {
            foldersOnly = folders;
            Text = "Freelder 0.3.4 - " + (folders ? Language.Text("Scegli una cartella", "Select a folder") : Language.Text("Scegli un file", "Select a file"));
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(246, 247, 249);
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = true;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            MinimumSize = new Size(Math.Min(640, area.Width), Math.Min(420, area.Height));
            Size = new Size(Math.Min(850, area.Width), Math.Min(590, area.Height));
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 5 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            var hint = new Label { Text = Language.Text("Sfoglia o inserisci il percorso completo. Nessun file verrà aperto.", "Browse or enter the full path. No file contents will be opened."), AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };
            layout.Controls.Add(hint, 0, 0);
            var nav = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0, 0, 0, 8) };
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            nav.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            nav.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            drivesButton = PickerButton("drivesButton", Language.Text("Unità", "Drives"), 78);
            upButton = PickerButton("upButton", Language.Text("Su", "Up"), 62);
            pathBox = new TextBox { Name = "pathBox", Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(4, 6, 4, 6) };
            goButton = PickerButton("goButton", Language.Text("Vai", "Go"), 74);
            nav.Controls.Add(drivesButton, 0, 0); nav.Controls.Add(upButton, 1, 0); nav.Controls.Add(pathBox, 2, 0); nav.Controls.Add(goButton, 3, 0);
            layout.Controls.Add(nav, 0, 1);
            entries = new ListView { Name = "entries", Dock = DockStyle.Fill, Margin = new Padding(0), View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false };
            entries.Columns.Add(Language.Text("Nome", "Name"), 470);
            entries.Columns.Add(Language.Text("Tipo", "Type"), 130);
            entries.SizeChanged += delegate
            {
                if (closing || entries.Disposing || entries.IsDisposed || entries.Columns.Count < 2) return;
                entries.Columns[0].Width = Math.Max(100, entries.ClientSize.Width - entries.Columns[1].Width - SystemInformation.VerticalScrollBarWidth - 4);
            };
            layout.Controls.Add(entries, 0, 2);
            status = new Label { Name = "status", AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 8), MinimumSize = new Size(0, 36) };
            layout.Controls.Add(status, 0, 3);
            var footer = new FlowLayoutPanel { Name = "footer", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = new Padding(0) };
            selectButton = PickerButton("selectButton", folders ? Language.Text("Analizza cartella", "Scan folder") : Language.Text("Analizza file", "Scan file"), 150);
            var cancel = PickerButton("cancelButton", Language.Text("Annulla", "Cancel"), 108);
            cancel.DialogResult = DialogResult.Cancel;
            footer.Controls.Add(cancel); footer.Controls.Add(selectButton);
            layout.Controls.Add(footer, 0, 4);
            CancelButton = cancel;
            selectButton.Click += delegate { Choose(); };
            drivesButton.Click += delegate { LoadDirectory(null); };
            upButton.Click += delegate { LoadDirectory(ParentOf(directory)); };
            goButton.Click += delegate { Go(); };
            pathBox.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Go(); } };
            entries.SelectedIndexChanged += delegate
            {
                if (closing || updating || entries.Disposing || entries.IsDisposed || entries.SelectedItems.Count != 1) return;
                var entry = (NativePath.Entry)entries.SelectedItems[0].Tag;
                pathBox.Text = NativePath.ToDisplayPath(entry.Path);
            };
            entries.ItemActivate += delegate
            {
                if (closing || entries.Disposing || entries.IsDisposed || entries.SelectedItems.Count != 1) return;
                var entry = (NativePath.Entry)entries.SelectedItems[0].Tag;
                pathBox.Text = NativePath.ToDisplayPath(entry.Path);
                if (entry.IsDirectory) LoadDirectory(pathBox.Text); else Choose();
            };
            loader.DoWork += delegate(object sender, DoWorkEventArgs e)
            {
                var result = new Listing();
                string target = e.Argument as string;
                if (target == null)
                {
                    foreach (string drive in Directory.GetLogicalDrives()) result.Items.Add(new NativePath.Entry { Path = drive, IsDirectory = true });
                }
                else
                {
                    int error;
                    result.Items.AddRange(ReadEntries(target, foldersOnly, out error));
                    result.Error = error;
                }
                e.Result = result;
            };
            loader.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e)
            {
                if (closing || IsDisposed || Disposing) return;
                SetLoading(false);
                if (e.Error != null) { directory = null; upButton.Enabled = false; status.Text = Language.Text("Impossibile elencare la cartella.", "Could not list the folder."); return; }
                var result = (Listing)e.Result;
                directory = pendingDrives ? null : pendingDirectory;
                pathBox.Text = directory ?? String.Empty;
                updating = true;
                entries.BeginUpdate();
                try
                {
                    entries.Items.Clear();
                    foreach (var entry in result.Items)
                    {
                        string display = NativePath.ToDisplayPath(entry.Path);
                        int index = display.LastIndexOf('\\');
                        string name = index < 0 || index == display.Length - 1 ? display : display.Substring(index + 1);
                        var row = new ListViewItem(name);
                        row.SubItems.Add(entry.IsDirectory ? Language.Text("Cartella", "Folder") : Language.Text("File", "File"));
                        row.Tag = entry;
                        entries.Items.Add(row);
                    }
                }
                finally { entries.EndUpdate(); updating = false; }
                status.Text = result.Error == 0 ? Language.Text("Elementi: ", "Items: ") + result.Items.Count : Language.Text("Elenco non completo. Errore Win32: ", "Listing incomplete. Win32 error: ") + result.Error;
                upButton.Enabled = directory != null;
            };
            FormClosing += delegate { closing = true; };
            Shown += delegate { MainForm.FitToScreen(this); LoadDirectory(initialDirectory); };
        }

        private static Button PickerButton(string name, string text, int minWidth)
        {
            return new Button { Name = name, Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(minWidth, 34), Padding = new Padding(6, 3, 6, 3), Margin = new Padding(3), Anchor = AnchorStyles.None };
        }

        private void SetLoading(bool active)
        {
            entries.Enabled = drivesButton.Enabled = goButton.Enabled = selectButton.Enabled = pathBox.Enabled = !active;
            upButton.Enabled = !active && directory != null;
        }

        private void LoadDirectory(string target)
        {
            if (loader.IsBusy) return;
            pendingDrives = String.IsNullOrEmpty(target);
            pendingDirectory = pendingDrives ? null : target;
            updating = true;
            try { entries.Items.Clear(); pathBox.Text = pendingDirectory ?? String.Empty; }
            finally { updating = false; }
            SetLoading(true);
            status.Text = Language.Text("Caricamento…", "Loading…");
            loader.RunWorkerAsync(pendingDirectory);
        }

        private void Go()
        {
            Act(true);
        }

        private void Choose()
        {
            Act(false);
        }

        private void Act(bool go)
        {
            if (loader.IsBusy) return;
            string exact;
            bool navigate;
            int error;
            if (!ResolveAction(pathBox.Text, foldersOnly, go, out exact, out navigate, out error))
            {
                string prepared, display;
                bool trailing;
                if (!TryPrepareInput(pathBox.Text, out prepared, out display, out trailing))
                    status.Text = Language.Text("Sintassi non valida. Lunghezza: ", "Invalid path syntax. Length: ") + pathBox.Text.Length + ". " + Language.Text("Verifica il percorso assoluto.", "Check the absolute path.");
                else
                    status.Text = Language.Text("Impossibile accedere al percorso o tipo errato. Errore Win32: ", "Path metadata unavailable or wrong item type. Win32 error: ") + error;
                status.Text += Language.Text(" | Elenco: ", " | Listing: ") + (directory ?? Language.Text("Unità", "Drives"));
                return;
            }
            if (navigate)
            {
                LoadDirectory(NativePath.ToDisplayPath(exact));
                return;
            }
            SelectedPath = exact;
            DialogResult = DialogResult.OK;
        }

    }

    internal static class NativePath
    {
        private const uint INVALID_FILE_ATTRIBUTES = 0xFFFFFFFF;
        private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WIN32_FIND_DATA
        {
            public FileAttributes dwFileAttributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME ftCreationTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME ftLastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME ftLastWriteTime;
            public uint nFileSizeHigh;
            public uint nFileSizeLow;
            public uint dwReserved0;
            public uint dwReserved1;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string cFileName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string cAlternateFileName;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFileAttributes(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindFirstFile(string lpFileName, out WIN32_FIND_DATA lpFindFileData);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FindNextFile(IntPtr hFindFile, out WIN32_FIND_DATA lpFindFileData);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FindClose(IntPtr hFindFile);

        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        public static bool TryExactPath(string path, out string exact)
        {
            exact = null;
            if (String.IsNullOrEmpty(path) || path.IndexOf('\0') >= 0 || path.IndexOf('/') >= 0) return false;
            if (path.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase) && !path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase) && !(path.Length >= 7 && path[5] == ':' && path[6] == '\\')) return false;
            string display = ToDisplayPath(path);
            if (display.StartsWith(@"\\.\", StringComparison.Ordinal) || display.StartsWith(@"\\?\", StringComparison.Ordinal)) return false;
            bool unc = display.StartsWith(@"\\", StringComparison.Ordinal);
            string tail;
            if (unc) tail = display.Substring(2);
            else
            {
                if (display.Length < 3 || !((display[0] >= 'A' && display[0] <= 'Z') || (display[0] >= 'a' && display[0] <= 'z')) || display[1] != ':' || display[2] != '\\') return false;
                tail = display.Substring(3);
            }
            if (tail.EndsWith("\\", StringComparison.Ordinal)) tail = tail.Substring(0, tail.Length - 1);
            string[] parts = tail.Length == 0 ? new string[0] : tail.Split('\\');
            if (unc && parts.Length < 2) return false;
            foreach (string part in parts)
            {
                if (part.Length == 0 || part == "." || part == ".." || part.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|' }) >= 0) return false;
            }
            exact = unc ? @"\\?\UNC\" + display.Substring(2) : @"\\?\" + display;
            return true;
        }

        public static bool TryResolve(string rawPath, out string resolvedPath, out bool isDirectory, out int error)
        {
            isDirectory = false;
            error = 123;
            if (!TryExactPath(rawPath, out resolvedPath)) return false;
            uint attrs = GetFileAttributes(resolvedPath);
            if (attrs == INVALID_FILE_ATTRIBUTES) { error = Marshal.GetLastWin32Error(); return false; }
            isDirectory = (attrs & FILE_ATTRIBUTE_DIRECTORY) != 0;
            error = 0;
            return true;
        }

        public static bool IsDirectory(string path)
        {
            uint attrs = GetFileAttributes(path);
            return attrs != INVALID_FILE_ATTRIBUTES && (attrs & FILE_ATTRIBUTE_DIRECTORY) != 0;
        }

        public static bool IsSafeDirectory(string path)
        {
            uint attrs = GetFileAttributes(path);
            return attrs != INVALID_FILE_ATTRIBUTES && (attrs & FILE_ATTRIBUTE_DIRECTORY) != 0 && (attrs & 0x400) == 0;
        }

        internal sealed class Entry
        {
            public string Path;
            public bool IsDirectory, IsReparsePoint;
        }

        public static int Enumerate(string dir, CancellationToken token, Action<Entry> visit)
        {
            token.ThrowIfCancellationRequested();
            int error = 0;
            string prefix = dir.TrimEnd('\\') + "\\";
            WIN32_FIND_DATA data;
            IntPtr h = FindFirstFile(prefix + "*", out data);
            if (h == INVALID_HANDLE_VALUE)
            {
                int e = Marshal.GetLastWin32Error();
                return e == 2 ? 0 : e;
            }
            try
            {
                do
                {
                    token.ThrowIfCancellationRequested();
                    if (data.cFileName == "." || data.cFileName == "..") continue;
                    visit(new Entry { Path = prefix + data.cFileName,
                        IsDirectory = (data.dwFileAttributes & FileAttributes.Directory) != 0,
                        IsReparsePoint = (data.dwFileAttributes & FileAttributes.ReparsePoint) != 0 });
                    token.ThrowIfCancellationRequested();
                } while (FindNextFile(h, out data));
                int e = Marshal.GetLastWin32Error();
                if (e != 18) error = e;
            }
            finally { FindClose(h); }
            token.ThrowIfCancellationRequested();
            return error;
        }

        public static string ToDisplayPath(string path)
        {
            if (String.IsNullOrEmpty(path)) return path;
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
                return @"\\" + path.Substring(8);
            if (path.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase))
                return path.Substring(4);
            return path;
        }

    }

    internal sealed class ScanRequest
    {
        public readonly string Path;
        public readonly CancellationToken Token;
        public ScanRequest(string path, CancellationToken token) { Path = path; Token = token; }
    }

    internal sealed class ScanProgress
    {
        public readonly long Files, Directories;
        public readonly int Locked, Skipped, Unverified, Percent;
        public ScanProgress(ScanResult result, int percent)
        {
            Files = result.FilesScanned; Directories = result.DirectoriesScanned;
            Locked = result.LockedResourceCount; Skipped = result.SkippedPathCount;
            Unverified = result.UnverifiedPathCount; Percent = percent;
        }
    }

    internal static class ScanReport
    {
        public static string Format(string path, string state, string status, ScanProgress progress, ScanResult result, TimeSpan elapsed)
        {
            var text = new StringBuilder();
            text.AppendLine(Language.Text("Freelder 0.3.4 - Report diagnostico", "Freelder 0.3.4 - Diagnostic report"));
            text.AppendLine(DateTime.Now.ToString("o"));
            text.AppendLine(Language.Text("Percorso: ", "Path: ") + NativePath.ToDisplayPath(path));
            text.AppendLine(Language.Text("Esito: ", "Result: ") + state);
            text.AppendLine(Language.Text("Stato: ", "Status: ") + status);
            text.AppendLine(Language.Text("Durata: ", "Duration: ") + elapsed.ToString());
            if (progress != null)
            {
                text.AppendLine(Language.Text("File analizzati: ", "Files scanned: ") + progress.Files);
                text.AppendLine(Language.Text("Cartelle analizzate: ", "Folders scanned: ") + progress.Directories);
                text.AppendLine(Language.Text("Risorse bloccate: ", "Locked resources: ") + progress.Locked);
                text.AppendLine(Language.Text("Percorsi saltati: ", "Skipped paths: ") + progress.Skipped);
                text.AppendLine(Language.Text("Non verificati: ", "Unverified: ") + progress.Unverified);
            }
            if (result != null)
            {
                text.AppendLine(Language.Text("Accesso DELETE radice: ", "Root DELETE access: ") + result.RootDeleteState + " (Win32: " + result.RootDeleteError + ")");
                text.AppendLine(Language.Text("Lista limitata: ", "List truncated: ") + result.RowsTruncated);
                foreach (var row in result.Items)
                    text.AppendLine(row.ProcessDisplay + " | PID " + row.ProcessId + " | " + NativePath.ToDisplayPath(row.ResourcePath) + " | " + row.SafetyText);
            }
            return text.ToString();
        }
    }

    internal sealed class ScanResult
    {
        public readonly List<LockItem> Items = new List<LockItem>();
        public long FilesScanned;
        public long DirectoriesScanned;
        public int ResolveError;
        public int LockedResourceCount;
        public int SkippedPathCount;
        public int UnverifiedPathCount;
        public bool RowsTruncated;
        public string ScanWarning { get { return (SkippedPathCount > 0 || UnverifiedPathCount > 0 || RowsTruncated) ? Language.Text(" Analisi parziale: ", " Partial scan: ") + SkippedPathCount + Language.Text(" saltati, ", " skipped, ") + UnverifiedPathCount + Language.Text(" non verificati", " unverified") + (RowsTruncated ? Language.Text(", lista limitata.", ", list truncated.") : ".") : ""; } }
        public DeleteProbeState RootDeleteState = DeleteProbeState.OtherError;
        public int RootDeleteError;
        public bool TargetIsDirectory;
        public string TargetPath;
        public FileIdentity RootIdentity;

        public int ProcessCount
        {
            get
            {
                var ids = new HashSet<int>();
                foreach (var i in Items) if (i.ProcessId > 0) ids.Add(i.ProcessId);
                return ids.Count;
            }
        }

        public bool HasProtectedProcesses
        {
            get
            {
                foreach (var i in Items) if (i.ProcessId > 0 && i.IsProtected) return true;
                return false;
            }
        }

        public bool HasReleasableProcesses
        {
            get
            {
                return GetUniqueReleasableProcesses().Count > 0;
            }
        }

        public List<LockItem> GetUniqueReleasableProcesses()
        {
            var result = new List<LockItem>();
            var ids = new HashSet<int>();
            var blocked = new HashSet<int>();
            foreach (var i in Items) if (i.IsProtected) blocked.Add(i.ProcessId);
            foreach (var i in Items)
            {
                if (i.ProcessId <= 0 || blocked.Contains(i.ProcessId) || ids.Contains(i.ProcessId)) continue;
                ids.Add(i.ProcessId);
                result.Add(i);
            }
            return result;
        }
    }

    internal sealed class LockItem
    {
        public string ResourcePath;
        public bool IsDirectory;
        public long ProcessStartTime;
        public FileIdentity Identity;
        public int ProcessId;
        public string ProcessName;
        public string RestartManagerName;
        public RestartManager.RM_APP_TYPE AppType;
        public bool IsProtected;
        public string ProtectionReason;

        public string ProcessDisplay
        {
            get
            {
                if (ProcessId <= 0) return Language.Text("Processo non identificato", "Process not identified");
                if (!String.IsNullOrEmpty(ProcessName)) return ProcessName + ".exe";
                if (!String.IsNullOrEmpty(RestartManagerName)) return RestartManagerName;
                return "PID " + ProcessId;
            }
        }

        public string SafetyText
        {
            get
            {
                if (ProcessId <= 0) return Language.Text("Non identificato", "Not identified");
                if (IsProtected) return Language.Text("PROTETTO — ", "PROTECTED — ") + ProtectionReason;
                return Language.Text("Liberabile", "Can be unlocked");
            }
        }
    }

    internal enum DeleteProbeState
    {
        Ready,
        SharingViolation,
        AccessDenied,
        OtherError
    }

    internal sealed class DeleteProbeResult
    {
        public DeleteProbeState State;
        public int ErrorCode;
    }

    internal static class TargetScanner
    {

        private const int ERROR_ACCESS_DENIED = 5;
        private const int ERROR_SHARING_VIOLATION = 32;
        private const int ERROR_LOCK_VIOLATION = 33;
        private const int MAX_DISPLAY_ROWS = 1000;
        private const uint DELETE_ACCESS = 0x00010000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint FILE_SHARE_DELETE = 0x00000004;
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        public static ScanResult Scan(string rawRoot, CancellationToken token, Action<ScanProgress> progress)
        {
            token.ThrowIfCancellationRequested();
            var result = new ScanResult();
            string root;
            bool isDirectory;
            int error;
            if (!NativePath.TryResolve(rawRoot, out root, out isDirectory, out error))
            {
                result.TargetPath = rawRoot;
                result.ResolveError = error == 0 ? 123 : error;
                return result;
            }
            result.TargetPath = root;
            result.TargetIsDirectory = isDirectory;
            var clock = Stopwatch.StartNew();
            Action<bool> publish = delegate(bool force)
            {
                token.ThrowIfCancellationRequested();
                if (progress != null && (force || clock.ElapsedMilliseconds >= 125))
                {
                    progress(new ScanProgress(result, result.TargetIsDirectory ? -1 : 0));
                    clock.Restart();
                }
            };
            publish(true);
            if (!result.TargetIsDirectory)
            {
                result.RootIdentity = NativeFileDelete.ReadIdentity(root);
                DeleteProbeResult fileProbe = ProbeDeleteAccess(root, false);
                result.RootDeleteState = fileProbe.State;
                result.RootDeleteError = fileProbe.ErrorCode;
                result.FilesScanned++;
                if (fileProbe.State == DeleteProbeState.SharingViolation)
                {
                    result.LockedResourceCount++;
                    publish(false);
                    AddLockRows(result, root, false, GetPathLockingProcesses(root, token), token);
                }
                publish(true);
                return result;
            }

            var stack = new Stack<string>();
            stack.Push(root);
            bool firstDirectory = true;
            while (stack.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string dir = stack.Pop();
                DeleteProbeResult probe = ProbeDeleteAccess(dir, true);
                result.DirectoriesScanned++;
                if (firstDirectory)
                {
                    result.RootDeleteState = probe.State;
                    result.RootDeleteError = probe.ErrorCode;
                    firstDirectory = false;
                }
                if (probe.State == DeleteProbeState.SharingViolation)
                {
                    result.LockedResourceCount++;
                    publish(false);
                    AddLockRows(result, dir, true, GetPathLockingProcesses(dir, token), token);
                }
                if (probe.State != DeleteProbeState.Ready && probe.State != DeleteProbeState.SharingViolation && !String.Equals(dir, root, StringComparison.Ordinal))
                    result.UnverifiedPathCount++;
                if (!NativePath.IsSafeDirectory(dir)) { result.SkippedPathCount++; publish(false); continue; }
                int enumerationError = NativePath.Enumerate(dir, token, delegate(NativePath.Entry entry)
                {
                    if (entry.IsDirectory)
                    {
                        if (entry.IsReparsePoint) result.SkippedPathCount++;
                        else stack.Push(entry.Path);
                    }
                    else
                    {
                        DeleteProbeResult fileProbe = ProbeDeleteAccess(entry.Path, false);
                        result.FilesScanned++;
                        if (fileProbe.State == DeleteProbeState.SharingViolation)
                        {
                            result.LockedResourceCount++;
                            publish(false);
                            AddLockRows(result, entry.Path, false, GetPathLockingProcesses(entry.Path, token), token);
                        }
                        else if (fileProbe.State != DeleteProbeState.Ready) result.UnverifiedPathCount++;
                    }
                    publish(false);
                });
                if (enumerationError != 0) result.SkippedPathCount++;
                publish(false);
            }
            publish(true);
            return result;
        }

        public static bool StillReportsLock(ScanResult scan, LockItem item)
        {

            foreach (var row in scan.Items)
            {
                if (row.ProcessId != item.ProcessId || row.ProcessStartTime != item.ProcessStartTime || row.IsProtected) continue;
                if (!row.IsDirectory && (row.Identity == null || !row.Identity.Matches(NativeFileDelete.ReadIdentity(row.ResourcePath)))) continue;
                if (ProbeDeleteAccess(row.ResourcePath, row.IsDirectory).State != DeleteProbeState.SharingViolation) continue;
                foreach (var candidate in GetPathLockingProcesses(row.ResourcePath, CancellationToken.None))
                    if (candidate.ProcessId == item.ProcessId && candidate.ProcessStartTime == item.ProcessStartTime) return true;
            }
            return false;
        }

        private static List<RestartManager.ProcessInfo> GetPathLockingProcesses(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            string rmPath = NativePath.ToDisplayPath(path);
            bool normal = rmPath.Length < 260;
            foreach (string part in rmPath.Split('\\'))
            {
                if (part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal)) normal = false;
                string stem = part.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
                if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" || stem == "CONIN$" || stem == "CONOUT$" ||
                    (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)))) normal = false;
            }
            var combined = RestartManager.GetLockingProcesses(normal ? rmPath : path);
            token.ThrowIfCancellationRequested();
            var seen = new HashSet<int>();
            foreach (var p in combined)
                if (p.ProcessId > 0) seen.Add(p.ProcessId);

            foreach (var p in DirectHandleScanner.GetProcessesHoldingPath(path, token))
            {
                if (p.ProcessId <= 0 || seen.Contains(p.ProcessId)) continue;
                seen.Add(p.ProcessId);
                combined.Add(p);
            }
            return combined;
        }

        private static void AddLockRows(ScanResult result, string resourcePath, bool isDirectory, List<RestartManager.ProcessInfo> processes, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            FileIdentity identity = isDirectory ? null : NativeFileDelete.ReadIdentity(resourcePath);
            if (processes.Count == 0)
            {
                if (result.Items.Count < MAX_DISPLAY_ROWS)
                {
                    result.Items.Add(new LockItem
                    {
                        ResourcePath = resourcePath,
                        IsDirectory = isDirectory,
                        Identity = identity,
                        ProcessId = 0,
                        ProcessName = "",
                        RestartManagerName = "",
                        AppType = RestartManager.RM_APP_TYPE.RmUnknownApp,
                        IsProtected = false,
                        ProtectionReason = ""
                    });
                }
                else result.RowsTruncated = true;
                return;
            }

            foreach (var p in processes)
            {
                token.ThrowIfCancellationRequested();
                if (result.Items.Count >= MAX_DISPLAY_ROWS) { result.RowsTruncated = true; break; }
                LockItem row = BuildLockItem(resourcePath, isDirectory, p);
                row.Identity = identity;
                result.Items.Add(row);
            }
        }

        private static DeleteProbeResult ProbeDeleteAccess(string path, bool isDirectory)
        {
            uint flags = (isDirectory ? FILE_FLAG_BACKUP_SEMANTICS : FILE_ATTRIBUTE_NORMAL) | 0x00200000;
            IntPtr handle = CreateFile(
                path,
                DELETE_ACCESS,
                FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                IntPtr.Zero,
                OPEN_EXISTING,
                flags,
                IntPtr.Zero);

            if (handle != INVALID_HANDLE_VALUE)
            {
                CloseHandle(handle);
                return new DeleteProbeResult { State = DeleteProbeState.Ready, ErrorCode = 0 };
            }

            int error = Marshal.GetLastWin32Error();
            if (error == ERROR_SHARING_VIOLATION || error == ERROR_LOCK_VIOLATION)
                return new DeleteProbeResult { State = DeleteProbeState.SharingViolation, ErrorCode = error };
            if (error == ERROR_ACCESS_DENIED)
                return new DeleteProbeResult { State = DeleteProbeState.AccessDenied, ErrorCode = error };

            return new DeleteProbeResult { State = DeleteProbeState.OtherError, ErrorCode = error };
        }

        private static LockItem BuildLockItem(string file, bool isDirectory, RestartManager.ProcessInfo p)
        {
            string processName = "";
            int sessionId = -1;
            bool identityVerified = false;
            bool critical = true;
            try
            {
                using (var process = Process.GetProcessById(p.ProcessId))
                {
                    processName = process.ProcessName;
                    sessionId = process.SessionId;
                    long start;
                    identityVerified = SafetyRules.TryGetStartTime(process.Handle, out start) && start == p.ProcessStartTime && p.ProcessStartTime != 0;
                    critical = SafetyRules.IsCriticalOrUnknown(process.Handle);
                }
            }
            catch { }

            string reason;
            bool protectedProcess = SafetyRules.IsProtected(p.ProcessId, processName, sessionId, p.AppType, out reason);
            if (!protectedProcess && (!identityVerified || critical))
            { protectedProcess = true; reason = Language.Text("identità o sicurezza non verificata", "identity or safety not verified"); }

            return new LockItem
            {
                ResourcePath = file,
                IsDirectory = isDirectory,
                ProcessStartTime = p.ProcessStartTime,
                ProcessId = p.ProcessId,
                ProcessName = processName,
                RestartManagerName = p.ApplicationName,
                AppType = p.AppType,
                IsProtected = protectedProcess,
                ProtectionReason = reason
            };
        }
    }

    internal static class DirectHandleScanner
    {
        private const int SystemExtendedHandleInformation = 64;
        private const int STATUS_INFO_LENGTH_MISMATCH = unchecked((int)0xC0000004);
        private const int STATUS_BUFFER_TOO_SMALL = unchecked((int)0xC0000023);
        private const uint PROCESS_DUP_HANDLE = 0x0040;
        private const uint DUPLICATE_SAME_ACCESS = 0x00000002;
        private const uint FILE_TYPE_DISK = 0x0001;
        private const uint FILE_NAME_NORMALIZED = 0x0;
        private const uint VOLUME_NAME_DOS = 0x0;

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX
        {
            public IntPtr Object;
            public IntPtr UniqueProcessId;
            public IntPtr HandleValue;
            public uint GrantedAccess;
            public ushort CreatorBackTraceIndex;
            public ushort ObjectTypeIndex;
            public uint HandleAttributes;
            public uint Reserved;
        }

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(
            int SystemInformationClass,
            IntPtr SystemInformation,
            int SystemInformationLength,
            out int ReturnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DuplicateHandle(
            IntPtr hSourceProcessHandle,
            IntPtr hSourceHandle,
            IntPtr hTargetProcessHandle,
            out IntPtr lpTargetHandle,
            uint dwDesiredAccess,
            bool bInheritHandle,
            uint dwOptions);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint GetFileType(IntPtr hFile);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(
            IntPtr hFile,
            StringBuilder lpszFilePath,
            uint cchFilePath,
            uint dwFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        public static List<RestartManager.ProcessInfo> GetProcessesHoldingPath(string targetPath, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var result = new List<RestartManager.ProcessInfo>();
            string wanted = NormalizePath(targetPath);
            if (String.IsNullOrEmpty(wanted)) return result;

            IntPtr buffer = IntPtr.Zero;
            var processHandles = new Dictionary<int, IntPtr>();
            var matched = new HashSet<int>();

            try
            {
                int size = 1024 * 1024;
                int needed;
                int status;

                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                    buffer = IntPtr.Zero;
                    buffer = Marshal.AllocHGlobal(size);
                    status = NtQuerySystemInformation(SystemExtendedHandleInformation, buffer, size, out needed);
                    if (status == 0) break;
                    if (status != STATUS_INFO_LENGTH_MISMATCH && status != STATUS_BUFFER_TOO_SMALL)
                        return result;

                    if (needed > size)
                        size = needed + (256 * 1024);
                    else
                        size *= 2;

                    if (size > 256 * 1024 * 1024)
                        return result;
                }

                long handleCount = Marshal.ReadIntPtr(buffer).ToInt64();
                if (handleCount < 0 || handleCount > 5000000) return result;

                int entrySize = Marshal.SizeOf(typeof(SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX));
                if (handleCount > (size - IntPtr.Size * 2L) / entrySize) return result;
                long firstEntry = buffer.ToInt64() + (IntPtr.Size * 2L);
                IntPtr currentProcess = GetCurrentProcess();
                int currentPid = Process.GetCurrentProcess().Id;

                for (long i = 0; i < handleCount; i++)
                {
                    token.ThrowIfCancellationRequested();
                    IntPtr entryPtr = new IntPtr(firstEntry + (i * entrySize));
                    var entry = (SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX)Marshal.PtrToStructure(
                        entryPtr, typeof(SYSTEM_HANDLE_TABLE_ENTRY_INFO_EX));

                    long rawPid = entry.UniqueProcessId.ToInt64();
                    if (rawPid <= 0 || rawPid > Int32.MaxValue) continue;
                    int pid = (int)rawPid;
                    if (pid == currentPid || matched.Contains(pid)) continue;

                    IntPtr ownerHandle;
                    if (!processHandles.TryGetValue(pid, out ownerHandle))
                    {
                        ownerHandle = OpenProcess(PROCESS_DUP_HANDLE | 0x1000, false, pid);
                        if (ownerHandle == IntPtr.Zero) ownerHandle = OpenProcess(PROCESS_DUP_HANDLE, false, pid);
                        processHandles[pid] = ownerHandle;
                    }
                    if (ownerHandle == IntPtr.Zero) continue;

                    IntPtr duplicate;
                    if (!DuplicateHandle(ownerHandle, entry.HandleValue, currentProcess, out duplicate, 0, false, DUPLICATE_SAME_ACCESS))
                        continue;

                    try
                    {
                        if (GetFileType(duplicate) != FILE_TYPE_DISK) continue;
                        string path = GetPathFromHandle(duplicate);
                        if (String.IsNullOrEmpty(path)) continue;
                        if (!String.Equals(NormalizePath(path), wanted, StringComparison.Ordinal)) continue;

                        long start;
                        SafetyRules.TryGetStartTime(ownerHandle, out start);
                        matched.Add(pid);
                        result.Add(new RestartManager.ProcessInfo
                        {
                            ProcessId = pid,
                            ProcessStartTime = start,
                            ApplicationName = "",
                            ServiceShortName = "",
                            AppType = RestartManager.RM_APP_TYPE.RmUnknownApp,
                            Restartable = false
                        });
                    }
                    finally
                    {
                        CloseHandle(duplicate);
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch
            {

            }
            finally
            {
                foreach (var pair in processHandles)
                {
                    if (pair.Value != IntPtr.Zero) CloseHandle(pair.Value);
                }
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            }

            return result;
        }

        private static string GetPathFromHandle(IntPtr handle)
        {
            var sb = new StringBuilder(1024);
            uint length = GetFinalPathNameByHandle(handle, sb, (uint)sb.Capacity, FILE_NAME_NORMALIZED | VOLUME_NAME_DOS);
            if (length == 0) return "";
            if (length >= (uint)sb.Capacity)
            {
                sb = new StringBuilder((int)length + 2);
                length = GetFinalPathNameByHandle(handle, sb, (uint)sb.Capacity, FILE_NAME_NORMALIZED | VOLUME_NAME_DOS);
                if (length == 0 || length >= (uint)sb.Capacity) return "";
            }
            return sb.ToString();
        }

        private static string NormalizePath(string path)
        {
            if (String.IsNullOrEmpty(path)) return "";
            string p = path;
            if (p.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
                p = @"\\" + p.Substring(8);
            else if (p.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase))
                p = p.Substring(4);

            return p.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }

    internal static class SafetyRules
    {
        private static readonly HashSet<string> CriticalNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "system", "registry", "idle", "smss", "csrss", "wininit", "winlogon",
            "services", "lsass", "svchost", "fontdrvhost", "dwm", "audiodg",
            "secure system", "memory compression", "msmpeng", "securityhealthservice",
            "searchindexer"
        };

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessTimes(IntPtr handle, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsProcessCritical(IntPtr handle, [MarshalAs(UnmanagedType.Bool)] out bool critical);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TerminateProcess(IntPtr handle, uint exitCode);

        public static bool TryGetStartTime(IntPtr handle, out long start)
        {
            long exit, kernel, user;
            if (!GetProcessTimes(handle, out start, out exit, out kernel, out user) || start == 0) { start = 0; return false; }
            return true;
        }
        public static bool IsCriticalOrUnknown(IntPtr handle)
        {
            bool critical;
            try { return !IsProcessCritical(handle, out critical) || critical; }
            catch { return true; }
        }
        public static bool VerifyProcess(Process process, LockItem item, out string reason)
        {
            reason = Language.Text("identità non verificata", "identity not verified");
            try
            {

                IntPtr handle = process.Handle;
                long start;
                if (process.Id != item.ProcessId || item.IsProtected || item.ProcessStartTime == 0 || !TryGetStartTime(handle, out start) || start != item.ProcessStartTime || process.HasExited) return false;
                if (!String.Equals(process.ProcessName, item.ProcessName, StringComparison.OrdinalIgnoreCase)) return false;
                if (IsProtected(process.Id, process.ProcessName, process.SessionId, item.AppType, out reason)) return false;
                if (IsCriticalOrUnknown(handle)) { reason = Language.Text("processo critico o non verificabile", "critical or unverifiable process"); return false; }
                return true;
            }
            catch { return false; }
        }
        public static void TerminateVerified(Process process, LockItem item)
        {
            string reason;
            if (!VerifyProcess(process, item, out reason)) throw new InvalidOperationException(Language.Text("Processo non verificabile: ", "Process could not be verified: ") + reason);
            if (!TerminateProcess(process.Handle, 1)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        public static bool IsProtected(int pid, string processName, int sessionId, RestartManager.RM_APP_TYPE appType, out string reason)
        {
            if (pid <= 4)
            {
                reason = Language.Text("processo di sistema", "system process");
                return true;
            }

            if (pid == Process.GetCurrentProcess().Id)
            {
                reason = Language.Text("è Freelder", "is Freelder");
                return true;
            }

            if (appType == RestartManager.RM_APP_TYPE.RmCritical)
            {
                reason = Language.Text("Windows lo segnala come critico", "Windows marks it as critical");
                return true;
            }

            if (appType == RestartManager.RM_APP_TYPE.RmService)
            {
                reason = Language.Text("servizio Windows", "Windows service");
                return true;
            }

            if (sessionId <= 0)
            {
                reason = Language.Text("sessione di sistema o non verificata", "system or unverified session");
                return true;
            }

            if (!String.IsNullOrEmpty(processName) && CriticalNames.Contains(processName))
            {
                reason = Language.Text("componente sensibile di Windows", "sensitive Windows component");
                return true;
            }

            reason = "";
            return false;
        }
    }

    internal static class RestartManager
    {
        private const int CCH_RM_SESSION_KEY = 32;
        private const int CCH_RM_MAX_APP_NAME = 255;
        private const int CCH_RM_MAX_SVC_NAME = 63;
        private const int ERROR_MORE_DATA = 234;

        internal enum RM_APP_TYPE
        {
            RmUnknownApp = 0,
            RmMainWindow = 1,
            RmOtherWindow = 2,
            RmService = 3,
            RmExplorer = 4,
            RmConsole = 5,
            RmCritical = 1000
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RM_UNIQUE_PROCESS
        {
            public int dwProcessId;
            public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct RM_PROCESS_INFO
        {
            public RM_UNIQUE_PROCESS Process;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_APP_NAME + 1)]
            public string strAppName;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_SVC_NAME + 1)]
            public string strServiceShortName;

            public RM_APP_TYPE ApplicationType;
            public uint AppStatus;
            public uint TSSessionId;

            [MarshalAs(UnmanagedType.Bool)]
            public bool bRestartable;
        }

        internal sealed class ProcessInfo
        {
            public int ProcessId;
            public long ProcessStartTime;
            public string ApplicationName;
            public string ServiceShortName;
            public RM_APP_TYPE AppType;
            public bool Restartable;
        }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, StringBuilder strSessionKey);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmRegisterResources(
            uint dwSessionHandle,
            uint nFiles,
            string[] rgsFilenames,
            uint nApplications,
            [In] RM_UNIQUE_PROCESS[] rgApplications,
            uint nServices,
            string[] rgsServiceNames);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmGetList(
            uint dwSessionHandle,
            out uint pnProcInfoNeeded,
            ref uint pnProcInfo,
            [In, Out] RM_PROCESS_INFO[] rgAffectedApps,
            ref uint lpdwRebootReasons);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmEndSession(uint pSessionHandle);

        public static List<ProcessInfo> GetLockingProcesses(string path)
        {
            var result = new List<ProcessInfo>();
            uint handle;
            var key = new StringBuilder(CCH_RM_SESSION_KEY + 1);
            int error = RmStartSession(out handle, 0, key);
            if (error != 0) return result;

            try
            {
                error = RmRegisterResources(handle, 1, new[] { path }, 0, null, 0, null);
                if (error != 0) return result;

                uint needed = 0;
                uint count = 0;
                uint reasons = 0;
                error = RmGetList(handle, out needed, ref count, null, ref reasons);

                if (error == 0 && needed == 0) return result;
                if (error != ERROR_MORE_DATA) return result;

                var info = new RM_PROCESS_INFO[needed];
                count = needed;
                error = RmGetList(handle, out needed, ref count, info, ref reasons);
                if (error != 0) return result;

                for (int i = 0; i < count; i++)
                {
                    result.Add(new ProcessInfo
                    {
                        ProcessId = info[i].Process.dwProcessId,
                        ProcessStartTime = ((long)(uint)info[i].Process.ProcessStartTime.dwHighDateTime << 32) | (uint)info[i].Process.ProcessStartTime.dwLowDateTime,
                        ApplicationName = info[i].strAppName,
                        ServiceShortName = info[i].strServiceShortName,
                        AppType = info[i].ApplicationType,
                        Restartable = info[i].bRestartable
                    });
                }
            }
            finally
            {
                RmEndSession(handle);
            }

            return result;
        }
    }
}
