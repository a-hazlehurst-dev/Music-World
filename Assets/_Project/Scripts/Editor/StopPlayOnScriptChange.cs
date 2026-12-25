using UnityEditor;

namespace MusicWorld.EditorTools
{
    /// <summary>
    /// When scripts change while the game is playing (for example after pulling new code), stop Play mode and
    /// recompile, instead of recompiling into the running game. A reload mid-play wipes the set-up done at
    /// start (the synth's voices and drum kit, the ticket gates' lanes), which then throws errors every frame.
    /// This sets the editor's "Script Changes While Playing" preference to "Stop Playing and Recompile".
    /// </summary>
    [InitializeOnLoad]
    static class StopPlayOnScriptChange
    {
        const string Key = "ScriptCompilationDuringPlay";
        const int StopPlayingAndRecompile = 2;

        static StopPlayOnScriptChange()
        {
            if (EditorPrefs.GetInt(Key, 0) != StopPlayingAndRecompile) EditorPrefs.SetInt(Key, StopPlayingAndRecompile);
        }
    }
}
