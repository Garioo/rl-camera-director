/// <summary>
/// Anything that can direct: keyboard (recording), random baseline, classifier, Q-learning, PPO.
/// Called 4 times per second. Returns 0 = keep the current shot, 1..CameraCount = cut to that camera.
/// </summary>
public interface IDirectorPolicy
{
    int ChooseAction(float[] observation);
}
