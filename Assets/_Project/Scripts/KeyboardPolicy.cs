using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Me as the director: keys 1–5 cut to cameras 1–5. A key press is held until the next
/// decision step, so the label lines up with the 4 Hz decision grid (up to 0.25 s delay).
/// </summary>
public class KeyboardPolicy : MonoBehaviour, IDirectorPolicy
{
    int pending; // 0 = no key pressed since the last decision

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        for (int i = 0; i < CameraDirector.CameraCount; i++)
            if (kb[Key.Digit1 + i].wasPressedThisFrame) pending = i + 1;
    }

    public int ChooseAction(float[] observation)
    {
        int action = pending;
        pending = 0;
        return action;
    }
}
