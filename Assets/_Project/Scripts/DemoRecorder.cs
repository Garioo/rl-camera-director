using System;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Recording mode: if the Episode > Recorder object is active when Play starts, every decision step (4 Hz) writes one CSV row with the
/// observation and the action taken, to Data/session_XX.csv. Session XX plays seeds XX*100,
/// XX*100+1, ... so every session sees different fights and none overlap the test seeds.
/// After episodesPerSession episodes the recorder closes the file and starts the next session by itself,
/// so one long Play run gives several sessions. Each session is listed in Data/sessions.csv with its start time and first seed.
/// </summary>
public class DemoRecorder : MonoBehaviour
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture; // '.' decimals, whatever the OS locale

    [Tooltip("Episodes (2 min each) per session file. Stopping Play early keeps the rows recorded so far.")]
    [SerializeField, Min(1)] int episodesPerSession = 1;

    EpisodeManager episode;
    CameraDirector director;
    StreamWriter writer;
    string dataDir;
    int session, rows, episodesInSession;

    void Start()
    {
        episode = GetComponentInParent<EpisodeManager>();
        director = GetComponentInParent<CameraDirector>();
        dataDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Data"));
        Directory.CreateDirectory(dataDir);

        episode.AutoRestart = false; // the recorder picks the next seed
        director.Decided += OnDecided;
        StartSession();
    }

    void FixedUpdate()
    {
        if (writer == null || !episode.IsFinished) return;
        writer.Flush();
        if (++episodesInSession < episodesPerSession) { episode.ResetEpisode(episode.Seed + 1); return; }
        EndSession();
        StartSession();
    }

    void StartSession()
    {
        session = 1;
        while (File.Exists(SessionPath(session))) session++;
        int firstSeed = session * 100;
        if (firstSeed + 99 >= EpisodeManager.TestSeedStart) Debug.LogError("Session seeds would reach the test seeds.");

        writer = new StreamWriter(SessionPath(session));
        writer.WriteLine($"session,seed,time,{string.Join(",", Observation.Names())},action,camera");

        string index = Path.Combine(dataDir, "sessions.csv");
        if (!File.Exists(index)) File.WriteAllText(index, "session,started_at,first_seed\n");
        File.AppendAllText(index, $"{session},{DateTime.Now:yyyy-MM-ddTHH:mm:ss},{firstSeed}\n");

        rows = 0;
        episodesInSession = 0;
        episode.ResetEpisode(firstSeed);
        Debug.Log($"Recording session {session} to {SessionPath(session)}");
    }

    void EndSession()
    {
        writer.Dispose();
        writer = null;
        Debug.Log($"Session {session}: {rows} rows saved.");
    }

    string SessionPath(int s) => Path.Combine(dataDir, $"session_{s:00}.csv");

    void OnDecided(int action)
    {
        if (writer == null) return;
        var obs = director.CurrentObservation;
        var line = new System.Text.StringBuilder();
        line.Append(session).Append(',').Append(episode.Seed).Append(',').Append(episode.EpisodeTime.ToString("0.00", Inv));
        foreach (float v in obs) line.Append(',').Append(v.ToString("0.####", Inv));
        // action: 0 = keep, 1..5 = cut. camera: the live camera after the decision (1..5), the classifier label.
        line.Append(',').Append(action).Append(',').Append((int)director.Live + 1);
        writer.WriteLine(line);
        rows++;
    }

    void OnDestroy()
    {
        if (director != null) director.Decided -= OnDecided;
        if (writer != null) EndSession();
    }

    void OnGUI() => GUI.Label(new Rect(10, 95, 400, 25), $"REC session {session:00}   {rows} rows");
}
