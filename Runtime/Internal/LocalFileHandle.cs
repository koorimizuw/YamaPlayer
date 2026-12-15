using System;
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components.Video;
using VRC.SDKBase;

namespace Yamadev.YamaStream
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class LocalFileHandle : PlayerHandle
    {
        const float _maxRate = 100000f;
        const string _rateParameter = "Rate";
        const float _holdLimit = 1f;
        const int _seekNone = 0;
        const int _seekAim = 1;
        const int _seekLanded = 2;
        const int _seekHold = 3;
        const int _seekDisabled = 4;
        const int _seekStarting = 5;

        [SerializeField] string[] _keys = new string[0];
        [SerializeField] float[] _durations = new float[0];
        [SerializeField] Behaviour[] _videoPlayers = new Behaviour[0];
        [SerializeField] AudioClip[] _audioClips = new AudioClip[0];
        [SerializeField] AudioSource _audioSource;
        [SerializeField] Renderer _renderer;
        [SerializeField] string _textureName = "_MainTex";
        MaterialPropertyBlock _properties;
        Animator _animator;
        Texture _texture;
        int _index = -1;
        bool _loading;
        bool _restarting;
        bool _looped;
        bool _paused;
        bool _loop;
        float _speed = 1f;
        float _time;
        float _lastLoaded;
        float _rate;
        int _seekState;
        int _pulseFrames;
        bool _seekPending;
        float _seekTarget;

        void Start()
        {
            _properties = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (_index < 0) return;
            if (_restarting)
            {
                _restarting = false;
                activate();
                return;
            }
            if (_loading)
            {
                if (!IsAudio) updateTexture();
                if (IsAudio || startReady()) started();
                return;
            }
            if (IsAudio)
            {
                if (!_paused && !_audioSource.isPlaying) finished();
                return;
            }

            updateTexture();
            if (_seekState != _seekNone && !_paused) _seekTarget += Time.deltaTime * _speed;
            if (_seekState >= _seekDisabled)
            {
                updateRestart();
                return;
            }

            _time += Time.deltaTime * _rate;
            if (_seekState != _seekNone) updateSeek();
            if (_time >= _durations[_index]) finished();
        }

        bool IsAudio => _index >= 0 && _audioClips[_index] != null;

        public override bool IsPlaying => _index >= 0 && !_loading && !_paused;

        public override bool IsLoading => _loading;

        public override float Duration => _index >= 0 ? _durations[_index] : 0f;

        float FrameStep => Time.deltaTime * _speed;

        public override float LastLoaded => _lastLoaded;

        public override Texture Texture => _texture;

        public override bool Loop
        {
            get => _loop;
            set => _loop = value;
        }

        public override float Speed
        {
            get => _speed;
            set
            {
                _speed = value;
                applyRate();
            }
        }

        public override float VideoTime
        {
            get
            {
                if (_index < 0 || _loading) return 0f;
                if (IsAudio) return _audioSource.time;
                return _seekState == _seekNone ? _time : Mathf.Min(_seekTarget, Duration);
            }
            set
            {
                if (_index < 0 || _loading) return;
                float target = Mathf.Clamp(value, 0f, Duration);
                if (IsAudio)
                {
                    _audioSource.time = target;
                    return;
                }

                if (_seekState == _seekNone)
                {
                    if (Mathf.Abs(target - _time) <= FrameStep) return;
                    _seekState = _seekAim;
                }
                else if (_seekState == _seekLanded) _seekPending = true;
                else if (_seekState == _seekHold)
                {
                    _seekState = _seekAim;
                    applyRate();
                }
                _seekTarget = target;
            }
        }

        public override void PlayUrl(VRCUrl url)
        {
            deactivate();
            int index = url != null ? Array.IndexOf(_keys, url.Get()) : -1;
            if (index < 0)
            {
                if (_listener != null) _listener.OnVideoError(VideoError.InvalidURL);
                return;
            }

            _index = index;
            _paused = false;
            _looped = false;
            _lastLoaded = Time.time;
            activate();
        }

        public override void Play()
        {
            if (_index < 0 || _loading || !_paused) return;
            _paused = false;
            if (IsAudio) _audioSource.UnPause();
            else applyRate();
            if (_listener != null) _listener.OnVideoPlay();
        }

        public override void Pause()
        {
            if (_index < 0 || _loading || _paused) return;
            _paused = true;
            if (IsAudio) _audioSource.Pause();
            else applyRate();
            if (_listener != null) _listener.OnVideoPause();
        }

        public override void Stop()
        {
            if (_index < 0) return;
            deactivate();
            if (_listener != null) _listener.OnVideoStop();
        }

        void activate()
        {
            _loading = true;
            _time = 0f;
            if (IsAudio)
            {
                _audioSource.clip = _audioClips[_index];
                _audioSource.loop = false;
                _audioSource.time = 0f;
                _audioSource.Play();
                return;
            }

            _animator = (Animator)_videoPlayers[_index].GetComponent(typeof(Animator));
            applyRate();
            _videoPlayers[_index].enabled = true;
        }

        void deactivate()
        {
            if (_index < 0) return;
            if (IsAudio)
            {
                _audioSource.Stop();
                _audioSource.clip = null;
            }
            else _videoPlayers[_index].enabled = false;

            _index = -1;
            _seekState = _seekNone;
            _seekPending = false;
            _loading = false;
            _restarting = false;
            _paused = false;
            _texture = null;
        }

        void started()
        {
            _loading = false;
            if (_listener == null) return;
            if (_looped)
            {
                _looped = false;
                _listener.OnVideoLoop();
                return;
            }

            _listener.OnVideoReady();
            _listener.OnVideoStart();
        }

        void finished()
        {
            if (!_loop)
            {
                if (_listener != null) _listener.OnVideoEnd();
                Stop();
                return;
            }

            _looped = true;
            _seekState = _seekNone;
            _seekPending = false;
            if (IsAudio)
            {
                activate();
                return;
            }

            _videoPlayers[_index].enabled = false;
            _loading = true;
            _restarting = true;
        }

        void applyRate()
        {
            if (_seekState == _seekLanded || _seekState == _seekHold) return;
            setRate(_paused ? 0f : _speed);
        }

        void setRate(float rate)
        {
            _rate = rate;
            if (_animator != null) _animator.SetFloat(_rateParameter, rate / _maxRate);
        }

        void updateSeek()
        {
            if (_seekState == _seekLanded)
            {
                _pulseFrames--;
                if (_pulseFrames > 0) return;

                _seekState = _seekPending ? _seekAim : _seekNone;
                _seekPending = false;
                applyRate();
                return;
            }

            float remaining = _seekTarget - _time;
            if (_seekState == _seekHold)
            {
                if (!_paused && remaining < 0f) return;

                _seekState = _seekNone;
                applyRate();
                return;
            }

            if (Mathf.Abs(remaining) <= FrameStep)
            {
                _seekState = _seekNone;
                return;
            }

            if (remaining < 0f)
            {
                if (!_paused && -remaining <= _holdLimit * _speed)
                {
                    setRate(0f);
                    _seekState = _seekHold;
                    return;
                }

                _videoPlayers[_index].enabled = false;
                _seekState = _seekDisabled;
                return;
            }

            float frame = Time.smoothDeltaTime;
            _pulseFrames = Mathf.CeilToInt((_rate + remaining / frame) / _maxRate);
            setRate(_rate + remaining / (frame * _pulseFrames));
            _seekState = _seekLanded;
        }

        void updateRestart()
        {
            if (_seekState == _seekDisabled)
            {
                _time = 0f;
                _videoPlayers[_index].enabled = true;
                _seekState = _seekStarting;
                return;
            }

            if (startReady()) _seekState = _seekAim;
        }

        bool startReady() => _texture != null;

        void updateTexture()
        {
            _renderer.GetPropertyBlock(_properties);
            Texture texture = _properties.GetTexture(_textureName);
            if (texture == _texture) return;

            _texture = texture;
            if (_listener != null) _listener.OnTextureUpdated();
        }
    }
}
