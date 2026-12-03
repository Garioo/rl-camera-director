using Unity.InferenceEngine;
using UnityEngine;

/// <summary>
/// The imitation director: runs the two MLPs trained in Python/imitation.ipynb (one ONNX file) on the shared
/// observation. Output: P(cut) from the when-model, then P(camera 1..5) from the where-model. Same rule as the
/// notebook's direct(): cut when P(cut) is above the threshold, to the most likely camera that is not live.
/// </summary>
public class ImitationPolicy : MonoBehaviour, IDirectorPolicy
{
    [Tooltip("Assets/_Project/Models/imitation_mlp.onnx, written by the notebook.")]
    [SerializeField] ModelAsset model;
    [Tooltip("Cut only when the model's P(cut) is above this. The notebook prints it: the value at which the model " +
             "cuts as often as I did in the training sessions.")]
    [SerializeField, Range(0f, 1f)] float cutThreshold = 0.234f;
    [Tooltip("Ignore predicted cuts until the current shot has lasted this long (seconds). 0 = raw model output.")]
    [SerializeField] float minShotLength = 1f;

    Worker worker;
    CameraDirector director;

    public int ChooseAction(float[] observation)
    {
        if (worker == null) // created on first use, so an unused ImitationPolicy without a model does no harm
        {
            if (model == null)
            {
                if (enabled) Debug.LogError("ImitationPolicy: no model assigned, keeping the current shot."); // log once
                enabled = false;
                return 0;
            }
            worker = new Worker(ModelLoader.Load(model), BackendType.CPU); // CPU: deterministic and plenty fast at 4 Hz
            director = GetComponentInParent<CameraDirector>();
        }

        using var input = new Tensor<float>(new TensorShape(1, Observation.Size), observation);
        worker.Schedule(input);
        float[] probs = ((Tensor<float>)worker.PeekOutput()).DownloadToArray(); // 0 = P(cut), 1..5 = P(camera)

        if (probs[0] <= cutThreshold || director.TimeSinceCut < minShotLength) return 0;

        int best = 0; // most likely camera 1..5 that is not live
        for (int a = 1; a <= CameraDirector.CameraCount; a++)
            if (a - 1 != (int)director.Live && (best == 0 || probs[a] > probs[best])) best = a;
        return best;
    }

    void OnDestroy() => worker?.Dispose();
}
