using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;

namespace FinalProjectFleetLink.UI
{
    public static class AppTheme
    {
        // --- Color Palette ---
        // Left gradient background
        public static readonly Color NavyDark = ColorTranslator.FromHtml("#0B2A4A");
        public static readonly Color NavyMedium = ColorTranslator.FromHtml("#14507A");
        
        // Brand & Accents
        public static readonly Color AmberAccent = ColorTranslator.FromHtml("#F5A623");
        public static readonly Color AmberHover = ColorTranslator.FromHtml("#E0961E");
        public static readonly Color AmberPressed = ColorTranslator.FromHtml("#C78314");

        // Neutral darks & lights
        public static readonly Color TextPrimary = ColorTranslator.FromHtml("#0F2942");
        public static readonly Color TextSecondary = ColorTranslator.FromHtml("#6B7C8F");
        public static readonly Color TextMuted = ColorTranslator.FromHtml("#94A3B8");
        public static readonly Color TextOnNavy = Color.White;
        public static readonly Color TextOnNavySecondary = ColorTranslator.FromHtml("#B8D0E5");

        // Surface & Borders
        public static readonly Color CardBackground = Color.White;
        public static readonly Color SurfaceBackground = ColorTranslator.FromHtml("#F8FAFC");
        public static readonly Color BorderDefault = ColorTranslator.FromHtml("#E2E8F0");
        public static readonly Color BorderHover = ColorTranslator.FromHtml("#CBD5E1");
        public static readonly Color FocusBorder = ColorTranslator.FromHtml("#F5A623");
        public static readonly Color FocusRingColor = Color.FromArgb(40, 245, 166, 35); // Soft glow

        // Feedback
        public static readonly Color ErrorText = ColorTranslator.FromHtml("#D64545");
        public static readonly Color ErrorBackground = ColorTranslator.FromHtml("#FEECEC");
        public static readonly Color ErrorBorder = ColorTranslator.FromHtml("#FCA5A5");

        public static readonly Color SuccessText = ColorTranslator.FromHtml("#16A34A");
        public static readonly Color SuccessBackground = ColorTranslator.FromHtml("#F0FDF4");

        // --- Typography ---
        private static readonly PrivateFontCollection _fontCollection = new PrivateFontCollection();
        private static readonly string _fontFamilyName;
        private static readonly string _iconFontFamilyName;

        static AppTheme()
        {
            _fontFamilyName = LoadEmbeddedFonts() ?? "Segoe UI";
            _iconFontFamilyName = ResolveIconFont();
        }

        private static string? LoadEmbeddedFonts()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                string[] resourceNames = assembly.GetManifestResourceNames();
                bool loaded = false;

                foreach (var name in resourceNames)
                {
                    if (name.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || 
                        name.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
                    {
                        using Stream? stream = assembly.GetManifestResourceStream(name);
                        if (stream != null)
                        {
                            byte[] fontData = new byte[stream.Length];
                            stream.ReadExactly(fontData, 0, (int)stream.Length);

                            IntPtr fontPtr = System.Runtime.InteropServices.Marshal.AllocCoTaskMem(fontData.Length);
                            try
                            {
                                System.Runtime.InteropServices.Marshal.Copy(fontData, 0, fontPtr, fontData.Length);
                                _fontCollection.AddMemoryFont(fontPtr, fontData.Length);
                                loaded = true;
                            }
                            finally
                            {
                                System.Runtime.InteropServices.Marshal.FreeCoTaskMem(fontPtr);
                            }
                        }
                    }
                }

                if (loaded && _fontCollection.Families.Length > 0)
                {
                    return _fontCollection.Families[0].Name;
                }
            }
            catch
            {
                // Fallback to Segoe UI
            }
            return null;
        }

        private static string ResolveIconFont()
        {
            // Prefer Segoe Fluent Icons (Windows 11), fallback to Segoe MDL2 Assets (Windows 10)
            using (var testFont = new Font("Segoe Fluent Icons", 9f))
            {
                if (testFont.Name.Equals("Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase))
                    return "Segoe Fluent Icons";
            }
            return "Segoe MDL2 Assets";
        }

        public static Font GetFont(float sizePt, FontStyle style = FontStyle.Regular)
        {
            try
            {
                if (_fontCollection.Families.Length > 0)
                {
                    return new Font(_fontCollection.Families[0], sizePt, style, GraphicsUnit.Point);
                }
            }
            catch { }
            return new Font(_fontFamilyName, sizePt, style, GraphicsUnit.Point);
        }

        public static Font GetIconFont(float sizePt)
        {
            return new Font(_iconFontFamilyName, sizePt, FontStyle.Regular, GraphicsUnit.Point);
        }

        // Standard typography scales
        public static Font DisplayTitle => GetFont(22f, FontStyle.Bold);
        public static Font HeadingLarge => GetFont(18f, FontStyle.Bold);
        public static Font HeadingMedium => GetFont(14f, FontStyle.Bold);
        public static Font BodyRegular => GetFont(10.5f, FontStyle.Regular);
        public static Font BodyMedium => GetFont(10.5f, FontStyle.Bold);
        public static Font BodySmall => GetFont(9f, FontStyle.Regular);
        public static Font Caption => GetFont(8f, FontStyle.Regular);
        public static Font Eyebrow => GetFont(8.5f, FontStyle.Bold);
    }

    public static class Icons
    {
        // Segoe Fluent Icons / Segoe MDL2 Assets verified Unicode hex glyphs
        public const string Person = "\uE77B";            // User / Contact
        public const string Mail = "\uE715";              // Mail envelope
        public const string Lock = "\uE72E";              // Padlock
        public const string EyeOpen = "\uE7B3";           // View / Eye
        public const string EyeSlash = "\uED1A";          // Hide / Closed Eye
        public const string ChevronRight = "\uE76C";      // Right arrow / Chevron
        public const string ArrowRight = "\uE72A";        // Forward arrow
        public const string CheckMark = "\uE73E";         // Checkmark
        public const string Warning = "\uE7BA";           // Warning triangle
        public const string Error = "\uEA39";             // Error circle / X
        public const string Truck = "\uE806";             // Transportation / Vehicle
        public const string Pin = "\uE707";               // Map pin
        public const string Shield = "\uEA18";            // Shield
        public const string Refresh = "\uE72C";           // Sync / Refresh
    }
}
