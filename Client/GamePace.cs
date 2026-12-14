using EnemySyncRevamped.Core;
using GlobalEnums;
using UnityEngine;

namespace EnemySyncRevamped.Client;

/// <summary>Watches for this game freezing in the middle of play, and gets it going again if time was left stopped.</summary>
internal static class GamePace {
    private const float StuckSeconds = 6f;
    private const float StuckScale = StallDetector.MinNormalRatio;

    private static readonly StallDetector Detector = new();

    /// <summary>This game cannot run enemies right now: teammates should.</summary>
    public static bool Stalled => Detector.Stalled;

    public static void Update() {
        var gm = GameManager.SilentInstance;
        if (gm == null || gm.isPaused || IsInventoryOpen() || gm.GameState != GameState.PLAYING || !Net.IsConnected) {
            Detector.Reset();
            return;
        }
        Detector.Tick(Time.unscaledDeltaTime, Time.deltaTime);
        if (Detector.SlowSeconds >= StuckSeconds) RestartTime(gm);
    }

    private static bool IsInventoryOpen() => PlayerData.instance is { isInventoryOpen: true };

    /// <summary>The game stops time for a moment on big hits. This long means that such a moment never ended.</summary>
    private static void RestartTime(GameManager gm) {
        bool stuck = false;
        int releasedControls = 0;
        float minControl = 1f;
        foreach (var control in TimeManager._timeControlInstances.ToArray()) {
            if (control.TimeScale >= StuckScale) continue;
            if (control.TimeScale < minControl) minControl = control.TimeScale;
            control.Release();
            releasedControls++;
            stuck = true;
        }
        float shakeBefore = TimeManager.CameraShakeTimeScale;
        int freezesBefore = CameraShakeManager._freezesRunning;
        if (shakeBefore < StuckScale) {
            CameraShakeManager._freezesRunning = 0;
            TimeManager.CameraShakeTimeScale = 1f;
            stuck = true;
        }
        float scaleBefore = TimeManager.TimeScale;
        if (scaleBefore < StuckScale) {
            TimeManager.TimeScale = 1f;
            stuck = true;
        }
        if (!stuck) return;
        int slowedBefore = gm.timeSlowedCount;
        gm.timeSlowedCount = TimeManager.TimeControlCount;
        Detector.Reset();
        Log.Warn(
            $"The game's time was stuck; started it again " +
            $"(controls={releasedControls}, minControl={minControl:0.###}, shake={shakeBefore:0.###}, " +
            $"freezes={freezesBefore}, timeScale={scaleBefore:0.###}, timeSlowed={slowedBefore}, " +
            $"dt={Time.deltaTime:0.###}/{Time.unscaledDeltaTime:0.###}, scene={gm.sceneName})");
    }
}
