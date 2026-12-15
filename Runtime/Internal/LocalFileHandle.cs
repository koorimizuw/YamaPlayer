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
        [SerializeField] string[] _keys = new string[0];
        [SerializeField] float[] _durations = new float[0];
        [SerializeField] AudioClip[] _audioClips = new AudioClip[0];
        [SerializeField] AudioSource _audioSource;
        int _index = -1;
        bool _loading;
        bool _looped;
        bool _paused;
        bool _loop;
        float _speed = 1f;
        float _lastLoaded;

        void Update()
        {
            if (_index < 0) return;
            if (_loading)
            {
                started();
                return;
            }
            if (!_paused && !_audioSource.isPlaying) finished();
        }

        public override bool IsPlaying => _index >= 0 && !_loading && !_paused;

        public override bool IsLoading => _loading;

        public override float Duration => _index >= 0 ? _durations[_index] : 0f;

        public override float LastLoaded => _lastLoaded;

        public override Texture Texture => null;

        public override bool Loop
        {
            get => _loop;
            set => _loop = value;
        }

        public override float Speed
        {
            get => _speed;
            set => _speed = value;
        }

        public override float VideoTime
        {
            get => _index < 0 || _loading ? 0f : _audioSource.time;
            set
            {
                if (_index < 0 || _loading) return;
                _audioSource.time = Mathf.Clamp(value, 0f, Duration);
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
            _audioSource.UnPause();
            if (_listener != null) _listener.OnVideoPlay();
        }

        public override void Pause()
        {
            if (_index < 0 || _loading || _paused) return;
            _paused = true;
            _audioSource.Pause();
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
            _audioSource.clip = _audioClips[_index];
            _audioSource.loop = false;
            _audioSource.time = 0f;
            _audioSource.Play();
        }

        void deactivate()
        {
            if (_index < 0) return;
            _audioSource.Stop();
            _audioSource.clip = null;
            _index = -1;
            _loading = false;
            _paused = false;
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
            activate();
        }
    }
}
