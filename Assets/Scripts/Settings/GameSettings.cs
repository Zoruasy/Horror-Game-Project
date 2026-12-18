using System;
using System.Collections.Generic;
using System.Linq;
using Ami.BroAudio;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using PostVolume = UnityEngine.Rendering.Volume;

public static class GameSettings
{
    public enum ShadowQuality { Off, Low, Medium, High }

    struct ShadowPreset
    {
        public float distance;
        public int resolution;
        public int cascades;
    }

    static readonly ShadowPreset[] shadowPresets =
    {
        new() { distance = 0f,  resolution = 256,  cascades = 1 },
        new() { distance = 20f, resolution = 1024, cascades = 1 },
        new() { distance = 40f, resolution = 2048, cascades = 2 },
        new() { distance = 80f, resolution = 4096, cascades = 4 },
    };

    const string File = SaveSystem.SettingsFile;

    // Audio
    const string VolumeKey = "volume";
    const string MusicKey = "music";
    const string SfxKey = "sfx";

    // Graphic
    const string BrightnessKey = "brightness";
    const string ShadowKey = "shadow";

    // Control
    const string SensitivityKey = "sensitivity";
    const string BindingsKey = "bindings";

    const string MixerPath = "MainAudioMixer";
    const string BroAudioMixerPath = "BroAudioMixer";
    const BroAudioType SfxTypes = BroAudioType.All & ~BroAudioType.Music;

    public const float MinSensitivity = 0.1f;
    public const float MaxSensitivity = 2f;

    // Audio
    public static float Volume { get; private set; } = 1f;
    public static float Music { get; private set; } = 1f;
    public static float Sfx { get; private set; } = 1f;

    // Graphic
    public static float Brightness { get; private set; } = 0.5f;
    public static ShadowQuality Shadow { get; private set; } = ShadowQuality.High;

    // Control
    public static float MouseSensitivity { get; private set; } = 1f;

    public static event Action BindingsChanged;

    public static AudioMixerGroup Output { get; private set; }
    public static AudioMixerGroup VoiceOutput { get; private set; }
    static AudioMixer mixer;
    const string GameVolumeParam = "GameVolume";
    const string VoiceVolumeParam = "VoiceVolume";
    static bool audioPaused;
    static readonly Dictionary<AudioSource, float> rawSources = new();
    static PostVolume brightnessVolume;
    static LiftGammaGain brightnessGamma;
    static readonly Dictionary<UniversalRenderPipelineAsset, ShadowPreset> shadowDefaults = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Load()
    {
        LoadMixer();
        SetVolume(SaveSystem.Get(File, VolumeKey, 1f));
        SetMusic(SaveSystem.Get(File, MusicKey, 1f));
        SetSfx(SaveSystem.Get(File, SfxKey, 1f));
        Brightness = Mathf.Clamp01(SaveSystem.Get(File, BrightnessKey, 0.5f));
        SetShadow(SaveSystem.Get(File, ShadowKey, ShadowQuality.High));
        SetMouseSensitivity(SaveSystem.Get(File, SensitivityKey, 1f));

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void LoadBindings()
    {
        string json = SaveSystem.Get(File, BindingsKey, "");
        if (!string.IsNullOrEmpty(json) && InputSystem.actions != null)
            InputSystem.actions.LoadBindingOverridesFromJson(json);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyBrightness();
        RouteUnassignedSources();
        ApplyAudio();
    }

    public static void Save() => SaveSystem.Flush(File);


    // ---- Audio ----

    public static void SetVolume(float value)
    {
        Volume = Mathf.Clamp01(value);
        AudioListener.volume = Volume;
        SaveSystem.Set(File, VolumeKey, Volume);
    }

    public static void SetMusic(float value)
    {
        Music = Mathf.Clamp01(value);
        BroAudio.SetVolume(BroAudioType.Music, Music);
        SaveSystem.Set(File, MusicKey, Music);
    }

    public static void SetSfx(float value)
    {
        Sfx = Mathf.Clamp01(value);
        BroAudio.SetVolume(SfxTypes, Sfx);
        ApplyRawSources();
        ApplyVoiceVolume();
        SaveSystem.Set(File, SfxKey, Sfx);
    }

    public static void ApplyAudio()
    {
        BroAudio.SetVolume(BroAudioType.Music, Music);
        BroAudio.SetVolume(SfxTypes, Sfx);
        ApplyRawSources();
        ApplyVoiceVolume();
    }

    public static void SetGameAudioPaused(bool paused)
    {
        if (!mixer) return;
        audioPaused = paused;
        if (paused) mixer.SetFloat(GameVolumeParam, -80f);
        else mixer.ClearFloat(GameVolumeParam);
        ApplyVoiceVolume();
    }

    static void ApplyVoiceVolume()
    {
        if (mixer) mixer.SetFloat(VoiceVolumeParam, audioPaused ? -80f : Mathf.Max(-80f, 20f * Mathf.Log10(Sfx)));
    }

    static void LoadMixer()
    {
        mixer = Resources.Load<AudioMixer>(MixerPath);
        if (!mixer)
        {
            Debug.LogWarning($"GameSettings: no AudioMixer at Resources/{MixerPath}.");
            return;
        }
        Output = mixer.FindMatchingGroups("Master/Game")[0];
        VoiceOutput = mixer.FindMatchingGroups("Master/Voice").FirstOrDefault();

        var broMixer = Resources.Load<AudioMixer>(BroAudioMixerPath);
        if (broMixer) broMixer.outputAudioMixerGroup = Output;
        else Debug.LogWarning($"GameSettings: no AudioMixer at Resources/{BroAudioMixerPath}.");
    }

    static void RouteUnassignedSources()
    {
        foreach (AudioSource dead in rawSources.Keys.Where(source => !source).ToList()) rawSources.Remove(dead);
        foreach (AudioSource source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (source.outputAudioMixerGroup || rawSources.ContainsKey(source)) continue;
            source.outputAudioMixerGroup = Output;
            rawSources[source] = source.volume;
        }
    }

    static void ApplyRawSources()
    {
        foreach (var pair in rawSources)
        {
            if (pair.Key) pair.Key.volume = pair.Value * Sfx;
        }
    }


    // ---- Graphic ----

    public static void SetBrightness(float value)
    {
        Brightness = Mathf.Clamp01(value);
        SaveSystem.Set(File, BrightnessKey, Brightness);
        ApplyBrightness();
    }

    static void ApplyBrightness()
    {
        if (!brightnessVolume)
        {
            var go = new GameObject("[Brightness]");
            Object.DontDestroyOnLoad(go);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            brightnessGamma = profile.Add<LiftGammaGain>();
            brightnessVolume = go.AddComponent<PostVolume>();
            brightnessVolume.isGlobal = true;
            brightnessVolume.priority = 50f;
            brightnessVolume.sharedProfile = profile;
        }

        brightnessGamma.gamma.Override(new Vector4(1f, 1f, 1f, Brightness - 0.5f));

        Camera cam = Camera.main;
        if (!Mathf.Approximately(Brightness, 0.5f) && cam
            && cam.TryGetComponent(out UniversalAdditionalCameraData data))
            data.renderPostProcessing = true;
    }

    public static void SetShadow(ShadowQuality value)
    {
        if (value < ShadowQuality.Off || value > ShadowQuality.High) value = ShadowQuality.High;
        Shadow = value;
        SaveSystem.Set(File, ShadowKey, Shadow);
        ApplyShadow();
    }

    static void ApplyShadow()
    {
        if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp) return;

        if (!shadowDefaults.ContainsKey(urp))
        {
            shadowDefaults[urp] = new ShadowPreset
            {
                distance = urp.shadowDistance,
                resolution = urp.mainLightShadowmapResolution,
                cascades = urp.shadowCascadeCount,
            };
        }

        ApplyPreset(urp, shadowPresets[(int)Shadow]);
    }

    static void ApplyPreset(UniversalRenderPipelineAsset urp, ShadowPreset preset)
    {
        urp.shadowDistance = preset.distance;
        urp.mainLightShadowmapResolution = preset.resolution;
        urp.shadowCascadeCount = preset.cascades;
    }

#if UNITY_EDITOR
    static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
    {
        if (change != UnityEditor.PlayModeStateChange.ExitingPlayMode) return;
        foreach (var pair in shadowDefaults)
        {
            if (pair.Key) ApplyPreset(pair.Key, pair.Value);
        }
        shadowDefaults.Clear();
    }
#endif


    // ---- Control ----

    public static void SetMouseSensitivity(float value)
    {
        MouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
        SaveSystem.Set(File, SensitivityKey, MouseSensitivity);
    }

    public static void SaveBindings()
    {
        if (InputSystem.actions == null) return;
        SaveSystem.Set(File, BindingsKey, InputSystem.actions.SaveBindingOverridesAsJson());
        Save();
    }

    public static void ResetBindings()
    {
        if (InputSystem.actions != null) InputSystem.actions.RemoveAllBindingOverrides();
        SaveSystem.DeleteKey(File, BindingsKey);
        Save();
        BindingsChanged?.Invoke();
    }
}
