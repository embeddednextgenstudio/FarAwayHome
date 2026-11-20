using System;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public enum PoliceVoiceContext { Patrol, Warning, Engage, Clear }
    [CreateAssetMenu(menuName="Far Away Home/Police Voice Profile")]
    public sealed class PoliceVoiceProfile : ScriptableObject
    {
        [Serializable] public sealed class Line
        {
            public string Id;
            public PoliceVoiceContext Context;
            [TextArea] public string Text;
            public AudioClip Clip;
        }
        public Line[] Lines;
        [Range(0,1)] public float Volume=.72f;
    }
}
