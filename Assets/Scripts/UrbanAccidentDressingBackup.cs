using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectXR.Environment
{
    public sealed class UrbanAccidentDressingBackup : MonoBehaviour
    {
        public Material originalGroundMaterial;
        public Material originalRoadMaterial;
        public Light originalSun;
        public Color originalSunColor;
        public float originalSunIntensity;
        public Quaternion originalSunRotation;
        public AmbientMode originalAmbientMode;
        public Color originalAmbientSkyColor;
        public Color originalAmbientEquatorColor;
        public Color originalAmbientGroundColor;
        public bool originalFog;
        public FogMode originalFogMode;
        public Color originalFogColor;
        public float originalFogStartDistance;
        public float originalFogEndDistance;
    }
}
