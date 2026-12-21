using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Unity remembers the last monitor and window size, so after a windowed
    /// run (e.g. the automated test) the game would come back small or on a
    /// side screen. On a normal start we always open full screen on the
    /// primary monitor at its native resolution. Explicit -screen-* / -monitor
    /// command line arguments still win.
    /// </summary>
    public static class DisplayBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Application.isEditor) return;
            foreach (var a in System.Environment.GetCommandLineArgs())
                if (a.StartsWith("-screen-") || a == "-monitor" || a == "-bbbautotest") return;

            var displays = new List<DisplayInfo>();
            Screen.GetDisplayLayout(displays);
            DisplayInfo primary = default; bool found = false;
            foreach (var d in displays)
                if (d.workArea.x == 0 && d.workArea.y == 0) { primary = d; found = true; break; }
            if (!found && displays.Count > 0) primary = displays[0];

            var current = Screen.mainWindowDisplayInfo;
            bool onPrimary = current.name == primary.name && current.width == primary.width && current.height == primary.height
                             && current.workArea.x == primary.workArea.x && current.workArea.y == primary.workArea.y;
            int w = primary.width > 0 ? primary.width : Screen.currentResolution.width;
            int h = primary.height > 0 ? primary.height : Screen.currentResolution.height;
            if (!onPrimary && primary.width > 0)
            {
                // the move is asynchronous: go full screen once the window is there
                var op = Screen.MoveMainWindowTo(primary, Vector2Int.zero);
                op.completed += _ => Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            }
            else Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
        }
    }
}
