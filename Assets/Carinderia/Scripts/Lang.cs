using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// English / Filipino text. Usage: Lang.T("Filipino text", "English text").
    /// The choice is stored on the device (PlayerPrefs), Filipino (Tagalog) by default.
    /// Dish names (Adobo, Sinigang...) stay the same in both languages.
    /// </summary>
    public static class Lang
    {
        const string Key = "carinderia_lang_en";
        static bool loaded;
        static bool english = false;

        public static bool English
        {
            get
            {
                if (!loaded) { english = PlayerPrefs.GetInt(Key, 0) == 1; loaded = true; }
                return english;
            }
            set
            {
                english = value;
                loaded = true;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static string T(string filipino, string englishText)
        {
            string s = English ? englishText : filipino;
            return Fill != null && s != null && s.IndexOf('{') >= 0 ? Fill(s) : s;
        }

        /// <summary>Fills in how people call you: {ka} = "Kuya Alfie" / "Ate Alfie", {boss} = "Boss Alfie",
        /// {iho} = iho / iha, {name} = "Alfie" (set by GameManager.Looks.cs). Other braces are left alone.</summary>
        public static System.Func<string, string> Fill;
    }
}
