using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class ScreenFx : MonoBehaviour
{
    public static float NightFactor { get; set; }
    /// <summary>演出用的额外夜色（Boss 登场等），与昼夜系统的 NightFactor 叠加后写入着色器。</summary>
    public static float NightBoost { get; set; }

    private static readonly int BloomTexture = Shader.PropertyToID("_BloomTex");
    private static readonly int BlurDirection = Shader.PropertyToID("_BlurDir");
    private static readonly int NightTint = Shader.PropertyToID("_NightTint");
    private static readonly Vector4 Horizontal = new Vector4(1f, 0f, 0f, 0f);
    private static readonly Vector4 Vertical = new Vector4(0f, 1f, 0f, 0f);
    private static ScreenFx active;
    private static float shakeStart, shakeEnd, shakeAmplitude;
    private static float punchAmplitude, punchStart, punchEnd;
    private float originalFov;
    private bool fovApplied;

    private Material material;
    private RenderTexture bloomA, bloomB;
    private Vector3 originalLocalPosition;
    private bool cameraOffsetApplied, slowingTime;

    public static void Setup(Camera camera)
    {
        if (camera && !camera.TryGetComponent<ScreenFx>(out _))
            camera.gameObject.AddComponent<ScreenFx>();
    }

    private void OnEnable()
    {
        Shader shader = Shader.Find("Lunhui/PostFx");
        if (!shader || !shader.isSupported)
        {
            enabled = false;
            return;
        }
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        active = this;
    }

    private static RenderTexture GetBloomTarget(RenderTextureDescriptor descriptor)
    {
        RenderTexture target = RenderTexture.GetTemporary(descriptor);
        target.filterMode = FilterMode.Bilinear;
        target.wrapMode = TextureWrapMode.Clamp;
        return target;
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (!material)
        {
            Graphics.Blit(source, destination);
            return;
        }

        RenderTextureDescriptor descriptor = source.descriptor;
        float scale = Mathf.Min(0.5f, 512f / source.height);
        descriptor.width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale));
        descriptor.height = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
        descriptor.depthBufferBits = 0;
        descriptor.msaaSamples = 1;
        descriptor.bindMS = false;
        descriptor.memoryless = RenderTextureMemoryless.None;
        descriptor.useMipMap = false;
        descriptor.autoGenerateMips = false;
        descriptor.mipCount = 1;
        descriptor.enableRandomWrite = false;
        descriptor.useDynamicScale = false;

        try
        {
            bloomA = GetBloomTarget(descriptor);
            bloomB = GetBloomTarget(descriptor);
            Graphics.Blit(source, bloomA, material, 0);
            for (int iteration = 0; iteration < 2; iteration++)
            {
                material.SetVector(BlurDirection, Horizontal);
                Graphics.Blit(bloomA, bloomB, material, 1);
                material.SetVector(BlurDirection, Vertical);
                Graphics.Blit(bloomB, bloomA, material, 1);
            }
            material.SetTexture(BloomTexture, bloomA);
            material.SetFloat(NightTint, Mathf.Clamp01(NightFactor + NightBoost));
            Graphics.Blit(source, destination, material, 2);
        }
        finally
        {
            ReleaseBloom();
        }
    }

    private void ReleaseBloom()
    {
        if (material) material.SetTexture(BloomTexture, null);
        if (bloomB) RenderTexture.ReleaseTemporary(bloomB);
        if (bloomA) RenderTexture.ReleaseTemporary(bloomA);
        bloomA = null;
        bloomB = null;
    }

    public static void Shake(float amplitude, float duration)
    {
        if (!active || amplitude <= 0f || duration <= 0f) return;
        float now = Time.unscaledTime;
        float remainingAmplitude = CurrentAmplitude(now);
        shakeAmplitude = Mathf.Max(remainingAmplitude, amplitude);
        shakeStart = now;
        shakeEnd = Mathf.Max(shakeEnd, now + duration);
    }

    private static float PunchAmount(float now)
    {
        if (now >= punchEnd || punchEnd <= punchStart) return 0f;
        return punchAmplitude * Mathf.Clamp01((punchEnd - now) / (punchEnd - punchStart));
    }

    public static void Punch(float degrees, float duration)
    {
        if (!active || degrees <= 0f || duration <= 0f) return;
        float now = Time.unscaledTime;
        float remaining = PunchAmount(now);
        punchAmplitude = Mathf.Max(remaining, degrees);
        punchStart = now;
        punchEnd = Mathf.Max(punchEnd, now + duration);
    }

    private static float CurrentAmplitude(float now)
    {
        if (now >= shakeEnd || shakeEnd <= shakeStart) return 0f;
        return shakeAmplitude * Mathf.Clamp01((shakeEnd - now) / (shakeEnd - shakeStart));
    }

    private void OnPreRender()
    {
        RestoreCamera();
        if (active != this) return;
        float now = Time.unscaledTime;
        float amplitude = CurrentAmplitude(now);
        if (amplitude <= 0f) return;
        Transform cameraTransform = transform;
        originalLocalPosition = cameraTransform.localPosition;
        cameraOffsetApplied = true;
        float phase = now - shakeStart;
        Vector3 offset = cameraTransform.right * Mathf.Sin(phase * 117f + 0.8f)
                       + cameraTransform.up * Mathf.Sin(phase * 151f + 2.1f);
        cameraTransform.position += offset * (0.7071f * amplitude);
        float punch = PunchAmount(now);
        if (punch > 0f)
        {
            var cam = GetComponent<Camera>();
            if (cam)
            {
                originalFov = cam.fieldOfView;
                cam.fieldOfView = Mathf.Max(10f, originalFov - punch);
                fovApplied = true;
            }
        }
    }

    private void OnPostRender() => RestoreCamera();

    private void RestoreCamera()
    {
        if (!cameraOffsetApplied) return;
        transform.localPosition = originalLocalPosition;
        cameraOffsetApplied = false;
        if (fovApplied)
        {
            var cam = GetComponent<Camera>();
            if (cam) cam.fieldOfView = originalFov;
            fovApplied = false;
        }
    }

    public static void SlowMo(float scale, float realSeconds)
    {
        if (!active || active.slowingTime || realSeconds <= 0f) return;
        active.StartCoroutine(active.SlowForRealtime(Mathf.Clamp01(scale), realSeconds));
    }

    private IEnumerator SlowForRealtime(float scale, float realSeconds)
    {
        slowingTime = true;
        Time.timeScale = scale;
        yield return new WaitForSecondsRealtime(realSeconds);
        Time.timeScale = 1f;
        slowingTime = false;
    }

    private void OnDisable()
    {
        RestoreCamera();
        if (active == this)
        {
            active = null;
            NightBoost = 0f;
            shakeAmplitude = shakeStart = shakeEnd = 0f;
            punchAmplitude = punchStart = punchEnd = 0f;
        }
        if (slowingTime)
        {
            StopAllCoroutines();
            Time.timeScale = 1f;
            slowingTime = false;
        }
        ReleaseBloom();
        if (material)
        {
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
            material = null;
        }
    }
}
