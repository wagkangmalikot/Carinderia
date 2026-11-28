using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// English / Filipino text. Usage: Lang.T("Filipino text", "English text").
    /// The choice is stored on the device (PlayerPrefs), English by default.
    /// Dish names (Adobo, Sinigang...) stay the same in both languages.
    /// </summary>
    public static class Lang
    {
        const string Key = "carinderia_lang_en";
        static bool loaded;
        static bool english = true;

        public static bool English
        {
            get
            {
                if (!loaded) { english = PlayerPrefs.GetInt(Key, 1) == 1; loaded = true; }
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

        public static string T(string filipino, string englishText) => English ? englishText : filipino;
    }
}
