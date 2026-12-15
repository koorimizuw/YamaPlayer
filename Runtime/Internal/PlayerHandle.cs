using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Yamadev.YamaStream
{
    public abstract class PlayerHandle : UdonSharpBehaviour
    {
        [SerializeField] protected VideoPlayerType _videoPlayerType;
        protected Listener _listener;

        public VideoPlayerType VideoPlayerType => _videoPlayerType;

        public Listener Listener
        {
            get => _listener;
            set => _listener = value;
        }

        public virtual PlayerHandle FallbackHandle => null;

        public virtual bool UseFallbackHandle
        {
            get => false;
            set { }
        }

        public abstract bool IsPlaying { get; }
        public abstract bool IsLoading { get; }
        public abstract float Duration { get; }
        public abstract float LastLoaded { get; }
        public abstract bool Loop { get; set; }
        public abstract float VideoTime { get; set; }
        public abstract Texture Texture { get; }

        public virtual float Speed
        {
            get => 1f;
            set { }
        }

        public virtual int MaxResolution
        {
            get => 0;
            set { }
        }

        public abstract void PlayUrl(VRCUrl url);
        public abstract void Play();
        public abstract void Pause();
        public abstract void Stop();
    }
}
