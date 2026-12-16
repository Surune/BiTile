#if UNITY_EDITOR
using UnityEngine;

public static class PuzzleDevelopmentGUI
{
    public static void Draw(PuzzleBoard puzzleBoard)
    {
        if (GUILayout.Button("Reload", GUILayout.Width(200f), GUILayout.Height(50f)))
        {
            puzzleBoard.ReloadLevelInfo();
        }
    }
}
#endif
