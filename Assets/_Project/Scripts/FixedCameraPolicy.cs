using UnityEngine;

/// <summary>
/// Baseline that never leaves one camera. Run it with Evaluation once per camera to see which
/// camera the reward prefers on its own: a sanity check on the reward design.
/// </summary>
public class FixedCameraPolicy : MonoBehaviour, IDirectorPolicy
{
    [SerializeField] Shot shot = Shot.Wide;

    public int ChooseAction(float[] observation) => (int)shot + 1;
}
