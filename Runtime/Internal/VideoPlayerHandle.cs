
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components.Video;
using VRC.SDK3.Video.Components.Base;
using VRC.SDKBase;
using VRC.Udon.Common.Enums;

namespace Yamadev.YamaStream
{
    [RequireComponent(typeof(BaseVRCVideoPlayer))]
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class VideoPlayerHandle : PlayerHandle
    {
        [SerializeField] string _textureName = "_MainTex";
        [SerializeField] bool _useMaterial;
        // [SerializeField] bool _fixFlicker;
        [SerializeField] Material _blitMaterial;
        [SerializeField] VideoPlayerHandle _fallbackHandle;
        [SerializeField] Animator _animator;
        BaseVRCVideoPlayer _baseVideoPlayer;
        Renderer _renderer;
        MaterialPropertyBlock _properties;
        Texture _texture;
        RenderTexture _blitTexture;
        bool _useFallbackHandle;

        VRCUrl _url = VRCUrl.Empty;
        bool _stopped = true;
        bool _loading;
        float _lastLoaded;
        float _speed = 1f;
        int _maxResolution;
        bool _animatorBound;

        void Start()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _properties = new MaterialPropertyBlock();
        }

#if UNITY_EDITOR && AVPRO_DEBUG
        private void Update()
        {
            if (_videoPlayerType == VideoPlayerType.AVProVideoPlayer && 
                _stopped && BaseVideoPlayer.IsPlaying)
                OnVideoStart();
        }
#endif

        BaseVRCVideoPlayer BaseVideoPlayer
        {
            get
            {
                if (_baseVideoPlayer == null) _baseVideoPlayer = GetComponent<BaseVRCVideoPlayer>();
                return _baseVideoPlayer;
            }
        }

        public override PlayerHandle FallbackHandle => _fallbackHandle;

        public override bool UseFallbackHandle
        {
            get
            {
                if (!Utilities.IsValid(_fallbackHandle)) return false;
                return _useFallbackHandle;
            }
            set
            {
                if (!Utilities.IsValid(_fallbackHandle) || _useFallbackHandle == value) return;
                _useFallbackHandle = value;
            }
        }

        public override bool IsPlaying
        {
            get
            {
                if (UseFallbackHandle) return _fallbackHandle.IsPlaying;
                if (BaseVideoPlayer == null) return false;
                return BaseVideoPlayer.IsPlaying;
            }
        }

        public override bool IsLoading
        {
            get
            {
                if (UseFallbackHandle) return _fallbackHandle.IsLoading;
                return _loading;
            }
        }

        public bool IsLive
        {
            get
            {
                if (UseFallbackHandle) return _fallbackHandle.IsLive;
                return float.IsInfinity(Duration);
            }
        }

        public override float Duration
        {
            get
            {
                if (UseFallbackHandle) return _fallbackHandle.Duration;
                return BaseVideoPlayer.GetDuration();
            }
        }

        public override float LastLoaded
        {
            get
            {
                if (UseFallbackHandle) return _fallbackHandle.LastLoaded;
                return _lastLoaded;
            }
        }

        public override bool Loop
        {
            get
            {
                if (UseFallbackHandle) return _fallbackHandle.Loop;
                return BaseVideoPlayer.Loop;
            }
            set
            {
                if (UseFallbackHandle)
                {
                    _fallbackHandle.Loop = value;
                    return;
                }
                BaseVideoPlayer.Loop = value;
            }
        }

        public override float Speed
        {
            get => _speed;
            set
            {
                _speed = value;
                setAnimatorFloat("Speed", value);
            }
        }

        public override int MaxResolution
        {
            get => _maxResolution;
            set
            {
                _maxResolution = value;
                setAnimatorFloat("Resolution", value / 4320f);
            }
        }

        void setAnimatorFloat(string name, float value)
        {
            if (_animator == null) return;
            if (!_animatorBound)
            {
                _animator.Rebind();
                _animatorBound = true;
            }
            _animator.SetFloat(name, value);
            _animator.Update(0f);
        }

        public override float VideoTime
        {
            get
            {
                if (UseFallbackHandle) return _fallbackHandle.VideoTime;
                return BaseVideoPlayer.GetTime();
            }
            set
            {
                if (UseFallbackHandle)
                {
                    _fallbackHandle.VideoTime = value;
                    return;
                }
                BaseVideoPlayer.SetTime(value);
            }
        }

        #region ListenerEvents
        public override void OnVideoReady()
        {
            if (_listener != null) _listener.OnVideoReady();
        }

        public override void OnVideoStart()
        {
            if (_stopped && !_loading)
            {
                BaseVideoPlayer.Stop();
                return;
            }
            if (_listener != null && _stopped)
            {
                _loading = false;
                _stopped = false;
                _listener.OnVideoStart();
                GetVideoTexture();
            }
        }

        public override void OnVideoEnd()
        {
            if (IsLive || Duration == 0) return;
            _url = VRCUrl.Empty;
            if (_listener != null) _listener.OnVideoEnd();
            Stop();
        }

        public override void OnVideoError(VideoError videoError)
        {
            _stopped = true;
            _loading = false;
            if (_listener != null) _listener.OnVideoError(videoError);
        }

        public override void OnVideoLoop()
        {
            if (_listener != null) _listener.OnVideoLoop();
        }
        #endregion

        public override void PlayUrl(VRCUrl url)
        {
            if (UseFallbackHandle)
            {
                _fallbackHandle.PlayUrl(url);
                return;
            }
            _url = url;
            _loading = true;
            _lastLoaded = UnityEngine.Time.time;
            BaseVideoPlayer.PlayURL(_url);
        }

        public override void Play()
        {
            if (UseFallbackHandle)
            {
                _fallbackHandle.Play();
                return;
            }
            if (_stopped || BaseVideoPlayer.IsPlaying) return;
            BaseVideoPlayer.Play();
            if (_listener != null) _listener.OnVideoPlay();
        }

        public override void Pause()
        {
            if (UseFallbackHandle)
            {
                _fallbackHandle.Pause();
                return;
            }
            if (_stopped || !BaseVideoPlayer.IsPlaying) return;
            BaseVideoPlayer.Pause();
            if (_listener != null) _listener.OnVideoPause();
        }

        public override void Stop()
        {
            if (UseFallbackHandle)
            {
                _fallbackHandle.Stop();
                return;
            }
            if (_stopped && !_loading) return;
            BaseVideoPlayer.Stop();
            _stopped = true;
            _loading = false;
            if (_listener != null) _listener.OnVideoStop();
        }

        void createBlitTexture(int width, int height)
        {
            _blitTexture = VRCRenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB64, RenderTextureReadWrite.sRGB, 1);
            _blitTexture.filterMode = FilterMode.Bilinear;
            _blitTexture.wrapMode = TextureWrapMode.Clamp;
        }

        public override Texture Texture
        {
            get
            {
                if (UseFallbackHandle) return _fallbackHandle.Texture;
                return _texture != null ? _blitTexture != null ? _blitTexture : _texture : null;
            }
        }

        void resetTexture()
        {
            _texture = null;
            if (_blitTexture != null)
            {
                _blitTexture.Release();
                _blitTexture = null;
            }
        }

        public void GetVideoTexture()
        {
            if (UseFallbackHandle)
            {
                _fallbackHandle.GetVideoTexture();
                return;
            }

            if (_renderer == null || _stopped)
            {
                resetTexture();
                return;
            }

            if (_useMaterial) _texture = _renderer.sharedMaterial.GetTexture(_textureName);
            else
            {
                _renderer.GetPropertyBlock(_properties);
                _texture = _properties.GetTexture(_textureName);
            }

            if (_videoPlayerType == VideoPlayerType.AVProVideoPlayer && _texture != null)
                SendCustomEventDelayedFrames(nameof(BlitLastUpdate), 0, EventTiming.LateUpdate);

            if (_listener != null) _listener.OnTextureUpdated();
            SendCustomEventDelayedFrames(nameof(GetVideoTexture), 1);
        }

        public void BlitLastUpdate()
        {
            if (_texture == null) return;
            if (_blitTexture == null || _blitTexture.width != _texture.width || _blitTexture.height != _texture.height)
                createBlitTexture(_texture.width, _texture.height);
            VRCGraphics.Blit(_texture, _blitTexture, _blitMaterial);
        }
    }
}
