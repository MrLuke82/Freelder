using System;
using System.IO;
using System.Globalization;
using System.Text;

namespace FreelderApp
{
    internal static class Language
    {

        internal static bool IsEnglish { get; private set; }
        internal static string Text(string italian, string english) { return IsEnglish ? english : italian; }
        internal static void Select(bool english) { IsEnglish = english; }
        internal static bool Resolve(string saved, string culture)
        {
            if (String.Equals(saved, "it", StringComparison.OrdinalIgnoreCase)) return false;
            if (String.Equals(saved, "en", StringComparison.OrdinalIgnoreCase)) return true;
            return !String.Equals(culture, "it", StringComparison.OrdinalIgnoreCase);
        }
        private static string PreferencePath()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (String.IsNullOrEmpty(root)) throw new IOException("Local application data unavailable.");
            return Path.Combine(root, "Freelder", "language.txt");
        }
        internal static void Initialize()
        {
            string saved = null;
            try { string path = PreferencePath(); if (File.Exists(path)) saved = File.ReadAllText(path).Trim(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            IsEnglish = Resolve(saved, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        }
        internal static void SavePreference(bool english)
        {
            string path = PreferencePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, english ? "en" : "it", Encoding.ASCII);
        }
    }
}
