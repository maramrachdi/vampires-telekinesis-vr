using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace VampireTelekinesis.EditorTools
{
    /// <summary>Plays the whole game automatically in the Game view; the Editor stays open afterwards.</summary>
    [InitializeOnLoad]
    public static class WatchPlaythrough
    {
        private const string Running = "Vampire.Watching";

        private class Report : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                if (!SessionState.GetBool(Running, false)) return;
                SessionState.EraseBool(Running);
                Debug.Log($"[Watch] Automatic playthrough: {result.TestStatus} in {result.Duration:0} s. {result.Message}");
                EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) GameSceneBuilder.Open(); };
            }
        }

        static WatchPlaythrough() => ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Report());

        [MenuItem("Vampire/4. Watch Automatic Playthrough", priority = 3)]
        public static void Run()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            GameSceneBuilder.Open();
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            SessionState.SetBool(Running, true);
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.PlayMode, testNames = new[] { "VampireTelekinesis.Tests.FullPlaythroughTest.Game_can_be_completed" }
            }));
        }
    }
}
