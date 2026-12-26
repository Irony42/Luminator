namespace Luminator.Core.Keyboard;

/// <summary>One key: its cell in the 6 x 22 colour grid and its place on the keyboard, in key widths.</summary>
/// <param name="Code">Physical key name, as in the browser's KeyboardEvent.code.</param>
/// <param name="ScanCode">Windows scan code (set 1), plus 0xE000 for extended keys.</param>
public sealed record Key(int Index, string Code, string Legend, int ScanCode, int Row, int Column,
    double Left, double Top, double Width, double Height)
{
    public int Cell => Row * KeyLayout.Columns + Column;
    public double X { get; } = Left + Width / 2;
    public double Y { get; } = Code == "Enter" ? 3.25 : Top + Height / 2;
    public bool IsIsoEnter => Code == "Enter";
}

/// <summary>Razer Ornata Chroma, ISO shape with French AZERTY legends. Same table as <c>effects.js</c>.</summary>
public static class KeyLayout
{
    public const int Rows = 6, Columns = 22;
    public const double Width = 22.5, Height = 6.25;

    private const int E0 = 0xE000;

    public static IReadOnlyList<Key> Keys { get; } = Build();

    private static readonly Dictionary<string, Key> ByCode = Keys.ToDictionary(k => k.Code);
    private static readonly Dictionary<int, Key> ByScanCode = Keys.Where(k => k.ScanCode != 0).ToDictionary(k => k.ScanCode);

    public static Key Get(string code) => ByCode[code];

    public static Key? FromScanCode(int scanCode) => ByScanCode.GetValueOrDefault(scanCode);

    private static List<Key> Build()
    {
        var keys = new List<Key>();
        int row = -1;
        double left = 0, top = 0;

        void Line(double y) { row++; top = y; left = 0; }
        void Gap(double width) => left += width;
        void Add(string code, string legend, int column, int scan, double width = 1, double height = 1)
        {
            keys.Add(new Key(keys.Count, code, legend, scan, row, column, left, top, width, height));
            left += width;
        }

        Line(0);
        Add("Escape", "Échap", 1, 0x01); Gap(1);
        Add("F1", "F1", 3, 0x3B); Add("F2", "F2", 4, 0x3C); Add("F3", "F3", 5, 0x3D); Add("F4", "F4", 6, 0x3E); Gap(0.5);
        Add("F5", "F5", 7, 0x3F); Add("F6", "F6", 8, 0x40); Add("F7", "F7", 9, 0x41); Add("F8", "F8", 10, 0x42); Gap(0.5);
        Add("F9", "F9", 11, 0x43); Add("F10", "F10", 12, 0x44); Add("F11", "F11", 13, 0x57); Add("F12", "F12", 14, 0x58); Gap(0.25);
        Add("PrintScreen", "Impr", 15, E0 + 0x37); Add("ScrollLock", "Arrêt", 16, 0x46); Add("Pause", "Pause", 17, 0);

        Line(1.25);
        Add("Backquote", "²", 1, 0x29);
        string[] digits = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0"];
        for (int i = 0; i < 10; i++) Add("Digit" + digits[i], digits[i], 2 + i, 0x02 + i);
        Add("Minus", ")", 12, 0x0C); Add("Equal", "=", 13, 0x0D); Add("Backspace", "←", 14, 0x0E, 2); Gap(0.25);
        Add("Insert", "Inser", 15, E0 + 0x52); Add("Home", "↖", 16, E0 + 0x47); Add("PageUp", "⇞", 17, E0 + 0x49); Gap(0.25);
        Add("NumLock", "Verr", 18, 0x45); Add("NumpadDivide", "/", 19, E0 + 0x35); Add("NumpadMultiply", "*", 20, 0x37); Add("NumpadSubtract", "-", 21, 0x4A);

        Line(2.25);
        Add("Tab", "Tab", 1, 0x0F, 1.5);
        Letters("QWERTYUIOP", "AZERTYUIOP", 2, 0x10);
        Add("BracketLeft", "^", 12, 0x1A); Add("BracketRight", "$", 13, 0x1B); Gap(1.75);
        Add("Delete", "Suppr", 15, E0 + 0x53); Add("End", "Fin", 16, E0 + 0x4F); Add("PageDown", "⇟", 17, E0 + 0x51); Gap(0.25);
        Add("Numpad7", "7", 18, 0x47); Add("Numpad8", "8", 19, 0x48); Add("Numpad9", "9", 20, 0x49); Add("NumpadAdd", "+", 21, 0x4E, 1, 2);

        Line(3.25);
        Add("CapsLock", "Maj", 1, 0x3A, 1.75);
        Letters("ASDFGHJKL", "QSDFGHJKL", 2, 0x1E);
        Add("Semicolon", "M", 11, 0x27); Add("Quote", "ù", 12, 0x28); Add("Backslash", "*", 13, 0x2B); Add("Enter", "↵", 14, 0x1C, 1.25); Gap(3.5);
        Add("Numpad4", "4", 18, 0x4B); Add("Numpad5", "5", 19, 0x4C); Add("Numpad6", "6", 20, 0x4D);

        Line(4.25);
        Add("ShiftLeft", "⇧", 1, 0x2A, 1.25); Add("IntlBackslash", "<", 2, 0x56);
        Letters("ZXCVBN", "WXCVBN", 3, 0x2C);
        Add("KeyM", ",", 9, 0x32); Add("Comma", ";", 10, 0x33); Add("Period", ":", 11, 0x34); Add("Slash", "!", 12, 0x35); Add("ShiftRight", "⇧", 14, 0x36, 2.75); Gap(1.25);
        Add("ArrowUp", "↑", 16, E0 + 0x48); Gap(1.25);
        Add("Numpad1", "1", 18, 0x4F); Add("Numpad2", "2", 19, 0x50); Add("Numpad3", "3", 20, 0x51); Add("NumpadEnter", "↵", 21, E0 + 0x1C, 1, 2);

        Line(5.25);
        Add("ControlLeft", "Ctrl", 1, 0x1D, 1.25); Add("MetaLeft", "Win", 2, E0 + 0x5B, 1.25); Add("AltLeft", "Alt", 3, 0x38, 1.25);
        Add("Space", "", 7, 0x39, 6.25); Add("AltRight", "AltGr", 11, E0 + 0x38, 1.25); Add("Fn", "Fn", 12, 0, 1.25);
        Add("ContextMenu", "≣", 13, E0 + 0x5D, 1.25); Add("ControlRight", "Ctrl", 14, E0 + 0x1D, 1.25); Gap(0.25);
        Add("ArrowLeft", "←", 15, E0 + 0x4B); Add("ArrowDown", "↓", 16, E0 + 0x50); Add("ArrowRight", "→", 17, E0 + 0x4D); Gap(0.25);
        Add("Numpad0", "0", 19, 0x52, 2); Add("NumpadDecimal", ".", 20, 0x53);
        return keys;

        void Letters(string physical, string legends, int column, int scan)
        {
            for (int i = 0; i < physical.Length; i++) Add("Key" + physical[i], legends[i].ToString(), column + i, scan + i);
        }
    }
}
