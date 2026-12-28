using System.IO;
using UnityEditor;

namespace VampireTelekinesis.EditorTools
{
    /// <summary>Offers to assemble the game the first time the project is opened.</summary>
    [InitializeOnLoad]
    internal static class FirstRun
    {
        private const string Asked = "Vampire.FirstRunAsked";

        static FirstRun()
        {
            if (UnityEngine.Application.isBatchMode || SessionState.GetBool(Asked, false) || File.Exists(GameSceneBuilder.ScenePath)) return;
            EditorApplication.update += Ask;
        }

        private static void Ask()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= Ask;
            SessionState.SetBool(Asked, true);
            if (EditorUtility.DisplayDialog("The Vampire's Telekinesis", "The game scene has not been assembled yet. Build it now? This takes a few minutes the first time.\n\n(You can also use the menu Vampire > 1.)", "Build the game", "Later"))
                GameSceneBuilder.BuildAll();
        }
    }
}
