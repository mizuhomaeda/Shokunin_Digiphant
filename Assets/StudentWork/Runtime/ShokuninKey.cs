using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Team Shokunin: reading a key press, whichever input system the project is
/// set to.
///
/// This project is set to the input system package, and
/// <c>ENABLE_LEGACY_INPUT_MANAGER</c> is therefore not defined. Every key in
/// the game was written as <c>Input.GetKeyDown</c> inside an
/// <c>#if ENABLE_LEGACY_INPUT_MANAGER</c>, which means the compiler threw all
/// of it away and none of those keys has ever done anything. The code looked
/// right, it compiled without a warning, and it was not there.
///
/// Everything that reads a key goes through here now, so there is one place
/// that knows which system is in use and one place to fix if that changes.
/// </summary>
public static class ShokuninKey
{
    /// <summary>The keys this game uses, named for what they are.</summary>
    public enum Key
    {
        One, Two, Three, Four,
        T, C, R, D, P, V, H,
        Enter
    }

    /// <summary>True on the frame the key goes down.</summary>
    public static bool Hit(Key key)
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var board = Keyboard.current;
        if (board == null) return false;

        switch (key)
        {
            case Key.One:   return board.digit1Key.wasPressedThisFrame;
            case Key.Two:   return board.digit2Key.wasPressedThisFrame;
            case Key.Three: return board.digit3Key.wasPressedThisFrame;
            case Key.Four:  return board.digit4Key.wasPressedThisFrame;
            case Key.T:     return board.tKey.wasPressedThisFrame;
            case Key.C:     return board.cKey.wasPressedThisFrame;
            case Key.R:     return board.rKey.wasPressedThisFrame;
            case Key.D:     return board.dKey.wasPressedThisFrame;
            case Key.P:     return board.pKey.wasPressedThisFrame;
            case Key.V:     return board.vKey.wasPressedThisFrame;
            case Key.H:     return board.hKey.wasPressedThisFrame;
            case Key.Enter: return board.enterKey.wasPressedThisFrame;
            default:        return false;
        }
#else
        switch (key)
        {
            case Key.One:   return Input.GetKeyDown(KeyCode.Alpha1);
            case Key.Two:   return Input.GetKeyDown(KeyCode.Alpha2);
            case Key.Three: return Input.GetKeyDown(KeyCode.Alpha3);
            case Key.Four:  return Input.GetKeyDown(KeyCode.Alpha4);
            case Key.T:     return Input.GetKeyDown(KeyCode.T);
            case Key.C:     return Input.GetKeyDown(KeyCode.C);
            case Key.R:     return Input.GetKeyDown(KeyCode.R);
            case Key.D:     return Input.GetKeyDown(KeyCode.D);
            case Key.P:     return Input.GetKeyDown(KeyCode.P);
            case Key.V:     return Input.GetKeyDown(KeyCode.V);
            case Key.H:     return Input.GetKeyDown(KeyCode.H);
            case Key.Enter: return Input.GetKeyDown(KeyCode.Return);
            default:        return false;
        }
#endif
    }

    /// <summary>
    /// True where the trunk swing is this game's own to read. Under the input
    /// system package ShokuninTrunkInput already reads T for itself, and two
    /// readers means two swings from one press.
    /// </summary>
    public static bool TrunkKeyIsOurs
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        get { return false; }
#else
        get { return true; }
#endif
    }
}
