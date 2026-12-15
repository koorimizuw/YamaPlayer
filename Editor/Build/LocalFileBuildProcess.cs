using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using VRC.SDKBase;
using Yamadev.YamaStream.Script;
using Object = UnityEngine.Object;

namespace Yamadev.YamaStream.Editor
{
    public class LocalFileBuildProcess : IProcessSceneWithReport
    {
        const string _protocol = "file://";

        public int callbackOrder => -90;

        public static bool IsSupported(Object clip) => clip is AudioClip;

        public static Type SlotType(Object clip) => clip == null || IsSupported(clip) ? typeof(AudioClip) : typeof(Object);

        public static string GetKey(Object clip)
        {
            if (!IsSupported(clip)) return string.Empty;
            return _protocol + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(clip));
        }

        public static string GetName(Object clip)
        {
            if (!IsSupported(clip)) return string.Empty;
            return _protocol + Path.GetFileName(AssetDatabase.GetAssetPath(clip));
        }

        public static bool NeedsStreaming(Object clip) => clip is AudioClip audioClip && audioClip.loadType != AudioClipLoadType.Streaming;

        public static GUIContent StreamingButton => new GUIContent(Localization.Get("changeToStreaming"), Localization.Get("changeToStreamingDesc"));

        public static void SetStreaming(Object clip)
        {
            AudioImporter importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
            if (importer == null) return;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            importer.defaultSampleSettings = settings;

            string platform = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget).ToString();
            if (importer.ContainsSampleSettingsOverride(platform))
            {
                AudioImporterSampleSettings platformSettings = importer.GetOverrideSampleSettings(platform);
                platformSettings.loadType = AudioClipLoadType.Streaming;
                importer.SetOverrideSampleSettings(platform, platformSettings);
            }

            importer.SaveAndReimport();
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            foreach (YamaPlayer player in Utils.FindComponentsInHierarthy<YamaPlayer>())
            {
                LocalFileHandle handle = player.GetComponentInChildren<LocalFileHandle>(true);
                if (handle == null) continue;

                List<Object> clips = new();
                foreach (PlayListContainer container in player.GetComponentsInChildren<PlayListContainer>(true))
                    foreach (Playlist playlist in container.ReadPlaylists())
                    {
                        if (!playlist.Active) continue;
                        foreach (PlaylistTrack track in playlist.Tracks)
                        {
                            if (track.Mode != VideoPlayerType.LocalFile) continue;
                            if (track.Clip is VideoClip) WarnVideoClip(track.Clip, player);
                            else if (IsSupported(track.Clip) && !clips.Contains(track.Clip)) clips.Add(track.Clip);
                        }
                    }

                AutoPlay autoPlay = player.GetComponentInChildren<AutoPlay>(true);
                if (autoPlay != null)
                {
                    Object clip = (Object)autoPlay.GetProgramVariable("_clip");
                    if (Convert.ToInt32(autoPlay.GetProgramVariable("_autoPlayMode")) == (int)AutoPlayMode.FromTrack
                        && Convert.ToInt32(autoPlay.GetProgramVariable("_videoPlayerType")) == (int)VideoPlayerType.LocalFile)
                    {
                        if (clip is VideoClip) WarnVideoClip(clip, player);
                        else if (IsSupported(clip) && !clips.Contains(clip)) clips.Add(clip);
                        autoPlay.SetProgramVariable("_url", new VRCUrl(GetKey(clip)));
                        autoPlay.SetProgramVariable("_originalUrl", GetName(clip));
                    }

                    autoPlay.SetProgramVariable("_clip", null);
                }

                foreach (PlayList list in player.GetComponentsInChildren<PlayList>(true))
                    foreach (PlaylistTrack track in list.Tracks) track.Clip = null;

                Generate(handle, clips);
            }
        }

        static void WarnVideoClip(Object clip, Object context)
        {
            Debug.LogWarning($"[YamaStream] {Localization.Get("localFileVideoNotSupported")} ({clip.name})", context);
        }

        void Generate(LocalFileHandle handle, List<Object> clips)
        {
            List<string> keys = new();
            List<float> durations = new();
            List<AudioClip> audioClips = new();
            foreach (Object clip in clips)
            {
                AudioClip audioClip = (AudioClip)clip;
                keys.Add(GetKey(clip));
                durations.Add(audioClip.length);
                audioClips.Add(audioClip);
            }

            handle.SetProgramVariable("_keys", keys.ToArray());
            handle.SetProgramVariable("_durations", durations.ToArray());
            handle.SetProgramVariable("_audioClips", audioClips.ToArray());
        }
    }
}
