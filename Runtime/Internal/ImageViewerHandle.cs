using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components.Video;
using VRC.SDK3.Image;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;

namespace Yamadev.YamaStream
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class ImageViewerHandle : PlayerHandle
    {
        VRCImageDownloader _downloader;
        VRCUrl _url = VRCUrl.Empty;
        Texture _texture;
        bool _loading;
        bool _playing;
        float _lastLoaded;

        public override bool IsPlaying => _playing;
        public override bool IsLoading => _loading;
        public override float Duration => 0f;
        public override float LastLoaded => _lastLoaded;
        public override Texture Texture => _texture;

        public override bool Loop
        {
            get => false;
            set { }
        }

        public override float VideoTime
        {
            get => 0f;
            set { }
        }

        public override void PlayUrl(VRCUrl url)
        {
            if (!Utilities.IsValid(_downloader)) _downloader = new VRCImageDownloader();
            _url = url;
            _loading = true;
            _lastLoaded = Time.time;
            _downloader.DownloadImage(url, null, (IUdonEventReceiver)this);
        }

        public override void Play()
        {
            if (_texture == null || _playing) return;
            _playing = true;
            if (_listener != null) _listener.OnVideoPlay();
        }

        public override void Pause()
        {
            if (_texture == null || !_playing) return;
            _playing = false;
            if (_listener != null) _listener.OnVideoPause();
        }

        public override void Stop()
        {
            if (_texture == null && !_loading) return;
            _url = VRCUrl.Empty;
            _texture = null;
            _loading = false;
            _playing = false;
            if (Utilities.IsValid(_downloader))
            {
                _downloader.Dispose();
                _downloader = null;
            }
            if (_listener != null) _listener.OnVideoStop();
        }

        public override void OnImageLoadSuccess(IVRCImageDownload result)
        {
            if (!result.Url.Equals(_url)) return;
            _texture = result.Result;
            _loading = false;
            if (_listener == null) return;
            _listener.OnVideoReady();
            _listener.OnVideoStart();
            _listener.OnTextureUpdated();
        }

        public override void OnImageLoadError(IVRCImageDownload result)
        {
            if (!result.Url.Equals(_url)) return;
            _loading = false;
            if (_listener != null) _listener.OnVideoError(ToVideoError(result.Error));
        }

        VideoError ToVideoError(VRCImageDownloadError error)
        {
            switch (error)
            {
                case VRCImageDownloadError.AccessDenied:
                    return VideoError.AccessDenied;
                case VRCImageDownloadError.InvalidURL:
                    return VideoError.InvalidURL;
                case VRCImageDownloadError.DownloadError:
                    return VideoError.PlayerError;
                case VRCImageDownloadError.TooManyRequests:
                    return VideoError.RateLimited;
                default:
                    return VideoError.Unknown;
            }
        }
    }
}
