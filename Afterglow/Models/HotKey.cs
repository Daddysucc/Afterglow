using System.Text;
using Avalonia.Input;

namespace Afterglow.Models;

public readonly record struct HotKey(PhysicalKey Key, KeyModifiers Modifiers = KeyModifiers.None)
{
    public static HotKey None { get; } = new();

    public override string ToString()
    {
        if (Key == PhysicalKey.None && Modifiers == KeyModifiers.None)
            return "< None >";

        var buffer = new StringBuilder();

        if (Modifiers.HasFlag(KeyModifiers.Control))
            buffer.Append("Ctrl + ");
        if (Modifiers.HasFlag(KeyModifiers.Shift))
            buffer.Append("Shift + ");
        if (Modifiers.HasFlag(KeyModifiers.Alt))
            buffer.Append("Alt + ");
        if (Modifiers.HasFlag(KeyModifiers.Meta))
            buffer.Append("Win + ");

        buffer.Append(GetKeyName(Key));

        return buffer.ToString();
    }

    // The key as it's printed on the keyboard (e.g. "↑" rather than "ArrowUp", "Page Up"
    // rather than "PageUp", "5" rather than "Digit5")
    internal static string GetKeyName(PhysicalKey key) =>
        key switch
        {
            PhysicalKey.ArrowUp => "↑",
            PhysicalKey.ArrowDown => "↓",
            PhysicalKey.ArrowLeft => "←",
            PhysicalKey.ArrowRight => "→",
            PhysicalKey.Escape => "Esc",
            PhysicalKey.Delete => "Del",
            PhysicalKey.Insert => "Ins",
            >= PhysicalKey.Digit0 and <= PhysicalKey.Digit9 => (
                (char)('0' + (key - PhysicalKey.Digit0))
            ).ToString(),
            >= PhysicalKey.NumPad0 and <= PhysicalKey.NumPad9 => "Num "
                + (char)('0' + (key - PhysicalKey.NumPad0)),
            PhysicalKey.NumPadAdd => "Num +",
            PhysicalKey.NumPadSubtract => "Num -",
            PhysicalKey.NumPadMultiply => "Num *",
            PhysicalKey.NumPadDivide => "Num /",
            PhysicalKey.NumPadDecimal => "Num .",
            PhysicalKey.NumPadEnter => "Num Enter",
            PhysicalKey.Minus => "-",
            PhysicalKey.Equal => "=",
            PhysicalKey.BracketLeft => "[",
            PhysicalKey.BracketRight => "]",
            PhysicalKey.Backslash => "\\",
            PhysicalKey.Semicolon => ";",
            PhysicalKey.Quote => "'",
            PhysicalKey.Comma => ",",
            PhysicalKey.Period => ".",
            PhysicalKey.Slash => "/",
            PhysicalKey.Backquote => "`",
            _ => SplitWords(key.ToString()),
        };

    // e.g. "PrintScreen" -> "Print Screen" (but "F11" stays as it is)
    private static string SplitWords(string name)
    {
        var buffer = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && char.IsLower(name[i - 1]))
                buffer.Append(' ');
            buffer.Append(name[i]);
        }

        return buffer.ToString();
    }
}
