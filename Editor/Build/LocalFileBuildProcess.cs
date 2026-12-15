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
        const string _rateControllerGuid = "07eff772b6ab47eea21e0299fc9cc011";

        public int callbackOrder => -90;

        public static bool IsSupported(Object clip) => clip is VideoClip || clip is AudioClip;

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
                            if (track.Mode == VideoPlayerType.LocalFile && IsSupported(track.Clip) && !clips.Contains(track.Clip))
                                clips.Add(track.Clip);
                    }

                AutoPlay autoPlay = player.GetComponentInChildren<AutoPlay>(true);
                if (autoPlay != null)
                {
                    Object clip = (Object)autoPlay.GetProgramVariable("_clip");
                    if (Convert.ToInt32(autoPlay.GetProgramVariable("_autoPlayMode")) == (int)AutoPlayMode.FromTrack
                        && Convert.ToInt32(autoPlay.GetProgramVariable("_videoPlayerType")) == (int)VideoPlayerType.LocalFile)
                    {
                        if (IsSupported(clip) && !clips.Contains(clip)) clips.Add(clip);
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

        void Generate(LocalFileHandle handle, List<Object> clips)
        {
            AudioSource audioSource = (AudioSource)handle.GetProgramVariable("_audioSource");
            Renderer renderer = (Renderer)handle.GetProgramVariable("_renderer");
            string textureName = (string)handle.GetProgramVariable("_textureName");
            RuntimeAnimatorController rateController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AssetDatabase.GUIDToAssetPath(_rateControllerGuid));

            List<string> keys = new();
            List<float> durations = new();
            List<Behaviour> videoPlayers = new();
            List<AudioClip> audioClips = new();
            foreach (Object clip in clips)
            {
                keys.Add(GetKey(clip));
                if (clip is AudioClip audioClip)
                {
                    durations.Add(audioClip.length);
                    videoPlayers.Add(null);
                    audioClips.Add(audioClip);
                    continue;
                }

                VideoClip videoClip = (VideoClip)clip;
                GameObject go = new GameObject(videoClip.name);
                go.transform.SetParent(handle.transform, false);
                VideoPlayer videoPlayer = go.AddComponent<VideoPlayer>();
                videoPlayer.source = VideoSource.VideoClip;
                videoPlayer.clip = videoClip;
                videoPlayer.playOnAwake = true;
                videoPlayer.isLooping = false;
                videoPlayer.skipOnDrop = true;
                videoPlayer.renderMode = VideoRenderMode.MaterialOverride;
                videoPlayer.targetMaterialRenderer = renderer;
                videoPlayer.targetMaterialProperty = textureName;
                videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                if (videoClip.audioTrackCount > 0)
                {
                    videoPlayer.EnableAudioTrack(0, true);
                    videoPlayer.SetTargetAudioSource(0, audioSource);
                }
                videoPlayer.enabled = false;
                go.AddComponent<Animator>().runtimeAnimatorController = rateController;

                durations.Add((float)videoClip.length);
                videoPlayers.Add(videoPlayer);
                audioClips.Add(null);
            }

            handle.SetProgramVariable("_keys", keys.ToArray());
            handle.SetProgramVariable("_durations", durations.ToArray());
            handle.SetProgramVariable("_videoPlayers", videoPlayers.ToArray());
            handle.SetProgramVariable("_audioClips", audioClips.ToArray());
        }
    }
}
