using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Cinemachine-only baseline: leaves the choice to Cinemachine's own shot rating, using the same rule as a
/// CinemachineClearShot over the five cameras. Each camera's Deoccluder rates its shot (ShotQuality:
/// 1, ×0.2 when the target is hidden or off screen, ×0.8 while the deoccluder is pushing the camera,
/// up to ×1.2 near the optimal distance). The live camera is kept unless another one rates strictly
/// higher, as in CinemachineClearShot.ChooseCurrentCamera, with ClearShot's Min Duration.
/// A camera without a Deoccluder (Overhead) keeps the default quality of 1.
/// </summary>
public class ClearShotPolicy : MonoBehaviour, IDirectorPolicy
{
    [Tooltip("ClearShot's Min Duration: seconds a shot stays live before another camera may take over.")]
    [SerializeField] float minDuration = 1f;

    CameraDirector director;

    void Start()
    {
        director = GetComponentInParent<CameraDirector>();
        if (director.Policy != (IDirectorPolicy)this) return; // not directing: leave the cameras as they are
        foreach (var cam in director.Cameras)
            if (cam.TryGetComponent(out CinemachineDeoccluder d)) d.ShotQualityEvaluation.Enabled = true;
    }

    public int ChooseAction(float[] observation)
    {
        if (director.TimeSinceCut < minDuration) return 0;
        int best = (int)director.Live;
        for (int c = 0; c < CameraDirector.CameraCount; c++)
            if (director.Cameras[c].State.ShotQuality > director.Cameras[best].State.ShotQuality) best = c;
        return best == (int)director.Live ? 0 : best + 1;
    }
}
