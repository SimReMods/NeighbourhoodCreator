using Hexa.NET.ImGui;
using Silk.NET.Input;

namespace NeighbourhoodCreator.Editor.UI.ImGuiBackend;

/// <summary>
/// Forwards Silk.NET mouse and keyboard events to ImGui's input queue. ImGui reads the queue at the next frame, so
/// the editor's own handlers (which run on the same events) see the previous frame's <c>WantCapture*</c> flags.
/// </summary>
internal sealed class ImGuiInput : IDisposable
{
    private readonly IInputContext _input;

    public ImGuiInput(IInputContext input)
    {
        _input = input;
        foreach (var m in input.Mice)
        {
            // Known before the first move, so widgets under a resting cursor are hovered at once.
            OnMouseMove(m, m.Position);
            m.MouseMove += OnMouseMove;
            m.MouseDown += OnMouseDown;
            m.MouseUp += OnMouseUp;
            m.Scroll += OnScroll;
        }
        foreach (var k in input.Keyboards)
        {
            k.KeyDown += OnKeyDown;
            k.KeyUp += OnKeyUp;
            k.KeyChar += OnKeyChar;
        }
    }

    private static void OnMouseMove(IMouse m, System.Numerics.Vector2 p) => ImGui.GetIO().AddMousePosEvent(p.X, p.Y);
    private static void OnMouseDown(IMouse m, MouseButton b) => MouseButtonEvent(b, true);
    private static void OnMouseUp(IMouse m, MouseButton b) => MouseButtonEvent(b, false);
    private static void OnScroll(IMouse m, ScrollWheel w) => ImGui.GetIO().AddMouseWheelEvent(w.X, w.Y);
    private static void OnKeyDown(IKeyboard k, Key key, int scancode) => KeyEvent(k, key, true);
    private static void OnKeyUp(IKeyboard k, Key key, int scancode) => KeyEvent(k, key, false);
    private static void OnKeyChar(IKeyboard k, char c) => ImGui.GetIO().AddInputCharacterUTF16(c);

    private static void MouseButtonEvent(MouseButton b, bool down)
    {
        int button = b switch
        {
            MouseButton.Left => 0,
            MouseButton.Right => 1,
            MouseButton.Middle => 2,
            MouseButton.Button4 => 3,
            MouseButton.Button5 => 4,
            _ => -1,
        };
        if (button >= 0) ImGui.GetIO().AddMouseButtonEvent(button, down);
    }

    /// <summary>Sends the modifier state first (ImGui swaps Cmd and Ctrl itself on macOS), then the key.</summary>
    private static void KeyEvent(IKeyboard k, Key key, bool down)
    {
        var io = ImGui.GetIO();
        io.AddKeyEvent(ImGuiKey.ModCtrl, k.IsKeyPressed(Key.ControlLeft) || k.IsKeyPressed(Key.ControlRight));
        io.AddKeyEvent(ImGuiKey.ModShift, k.IsKeyPressed(Key.ShiftLeft) || k.IsKeyPressed(Key.ShiftRight));
        io.AddKeyEvent(ImGuiKey.ModAlt, k.IsKeyPressed(Key.AltLeft) || k.IsKeyPressed(Key.AltRight));
        io.AddKeyEvent(ImGuiKey.ModSuper, k.IsKeyPressed(Key.SuperLeft) || k.IsKeyPressed(Key.SuperRight));
        var mapped = Map(key);
        if (mapped != ImGuiKey.None) io.AddKeyEvent(mapped, down);
    }

    private static ImGuiKey Map(Key key) => key switch
    {
        >= Key.A and <= Key.Z => ImGuiKey.A + (key - Key.A),
        >= Key.Number0 and <= Key.Number9 => ImGuiKey.Key0 + (key - Key.Number0),
        >= Key.F1 and <= Key.F24 => ImGuiKey.F1 + (key - Key.F1),
        >= Key.Keypad0 and <= Key.Keypad9 => ImGuiKey.Keypad0 + (key - Key.Keypad0),
        Key.Tab => ImGuiKey.Tab,
        Key.Left => ImGuiKey.LeftArrow,
        Key.Right => ImGuiKey.RightArrow,
        Key.Up => ImGuiKey.UpArrow,
        Key.Down => ImGuiKey.DownArrow,
        Key.PageUp => ImGuiKey.PageUp,
        Key.PageDown => ImGuiKey.PageDown,
        Key.Home => ImGuiKey.Home,
        Key.End => ImGuiKey.End,
        Key.Insert => ImGuiKey.Insert,
        Key.Delete => ImGuiKey.Delete,
        Key.Backspace => ImGuiKey.Backspace,
        Key.Space => ImGuiKey.Space,
        Key.Enter => ImGuiKey.Enter,
        Key.Escape => ImGuiKey.Escape,
        Key.Apostrophe => ImGuiKey.Apostrophe,
        Key.Comma => ImGuiKey.Comma,
        Key.Minus => ImGuiKey.Minus,
        Key.Period => ImGuiKey.Period,
        Key.Slash => ImGuiKey.Slash,
        Key.Semicolon => ImGuiKey.Semicolon,
        Key.Equal => ImGuiKey.Equal,
        Key.LeftBracket => ImGuiKey.LeftBracket,
        Key.BackSlash => ImGuiKey.Backslash,
        Key.RightBracket => ImGuiKey.RightBracket,
        Key.GraveAccent => ImGuiKey.GraveAccent,
        Key.CapsLock => ImGuiKey.CapsLock,
        Key.ScrollLock => ImGuiKey.ScrollLock,
        Key.NumLock => ImGuiKey.NumLock,
        Key.PrintScreen => ImGuiKey.PrintScreen,
        Key.Pause => ImGuiKey.Pause,
        Key.KeypadDecimal => ImGuiKey.KeypadDecimal,
        Key.KeypadDivide => ImGuiKey.KeypadDivide,
        Key.KeypadMultiply => ImGuiKey.KeypadMultiply,
        Key.KeypadSubtract => ImGuiKey.KeypadSubtract,
        Key.KeypadAdd => ImGuiKey.KeypadAdd,
        Key.KeypadEnter => ImGuiKey.KeypadEnter,
        Key.KeypadEqual => ImGuiKey.KeypadEqual,
        Key.ShiftLeft => ImGuiKey.LeftShift,
        Key.ControlLeft => ImGuiKey.LeftCtrl,
        Key.AltLeft => ImGuiKey.LeftAlt,
        Key.SuperLeft => ImGuiKey.LeftSuper,
        Key.ShiftRight => ImGuiKey.RightShift,
        Key.ControlRight => ImGuiKey.RightCtrl,
        Key.AltRight => ImGuiKey.RightAlt,
        Key.SuperRight => ImGuiKey.RightSuper,
        Key.Menu => ImGuiKey.Menu,
        _ => ImGuiKey.None,
    };

    public void Dispose()
    {
        foreach (var m in _input.Mice)
        {
            m.MouseMove -= OnMouseMove;
            m.MouseDown -= OnMouseDown;
            m.MouseUp -= OnMouseUp;
            m.Scroll -= OnScroll;
        }
        foreach (var k in _input.Keyboards)
        {
            k.KeyDown -= OnKeyDown;
            k.KeyUp -= OnKeyUp;
            k.KeyChar -= OnKeyChar;
        }
    }
}
