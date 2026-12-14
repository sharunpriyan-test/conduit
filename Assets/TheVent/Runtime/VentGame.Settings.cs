using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private const int FrameLimit = 60;
        private static readonly int[] FrameCaps = { 30, FrameLimit, 120, -1 };
        private static readonly int[] RenderScales = { 50, 60, 70, 80, 90, 100 };
        private const float DefaultMasterVolume = .78f, DefaultScareVolume = .73f;

        private float ambienceLevel, effectsLevel;
        private float fieldOfView, headMotion, signalEffects;
        private DisplayStyle displayStyle;
        private bool borderless, verticalSync, invertY, toggleLookBack, showControlStrip, largeText;
        private int fpsCap, renderScale;
        private int windowedWidth, windowedHeight;
        private bool LowEndDefault => SystemInfo.processorCount <= 4 || SystemInfo.graphicsMemorySize < 2048;

        private static float ReadSetting(string name, float fallback, float min = 0, float max = 1)
        {
            float value = PlayerPrefs.GetFloat(SaveKey + name, fallback);
            return float.IsNaN(value) ? fallback : Mathf.Clamp(value, min, max);
        }

        private static bool ReadSetting(string name, bool fallback) => PlayerPrefs.GetInt(SaveKey + name, fallback ? 1 : 0) == 1;

        private static int ReadChoice(string name, int fallback, int[] values)
        {
            int value = PlayerPrefs.GetInt(SaveKey + name, fallback);
            return System.Array.IndexOf(values, value) < 0 ? fallback : value;
        }

        private void LoadSettings()
        {
            volume = ReadSetting("volume", DefaultMasterVolume);
            scareVolume = ReadSetting("scares", DefaultScareVolume);
            ambienceLevel = ReadSetting("ambienceLevel", 1f);
            effectsLevel = ReadSetting("effectsLevel", 1f);
            displayStyle = automated ? DisplayStyle.PixelArt :
                GameplayDisplay.FromSavedValue(PlayerPrefs.GetInt(SaveKey + "displayStyle", 0));
            performanceMode = ReadSetting("performance", LowEndDefault);
            borderless = ReadSetting("borderless", false);
            verticalSync = ReadSetting("verticalSync", false);
            fpsCap = ReadChoice("fpsCap", FrameLimit, FrameCaps);
            renderScale = ReadChoice("renderScale", 100, RenderScales);
            windowedWidth = Mathf.Max(640, PlayerPrefs.GetInt(SaveKey + "windowedWidth", 1280));
            windowedHeight = Mathf.Max(420, PlayerPrefs.GetInt(SaveKey + "windowedHeight", 720));
            sensitivity = ReadSetting("sensitivity", 1, .15f, 3.2f);
            fieldOfView = ReadSetting("fieldOfView", DuctPlayer.DefaultFieldOfView, 45, 75);
            invertY = ReadSetting("invertY", false);
            toggleLookBack = ReadSetting("toggleLookBack", false);
            reducedMotion = ReadSetting("motion", false);
            headMotion = ReadSetting("headMotion", 1f);
            signalEffects = ReadSetting("signalEffects", 1f);
            largeText = ReadSetting("largeText", false);
            showControlStrip = ReadSetting("controlStrip", true);
        }

        private (float,float,float,float) savedSound;
        private (DisplayStyle,bool,bool,int,int,bool) savedDisplay;
        private (float,float,bool,bool) savedInput;
        private (bool,float,float,bool,bool) savedAccess;
        private int appliedFrameCap;
        private bool appliedVsync;
        private void RememberSettings()
        {
            savedSound=(volume,ambienceLevel,effectsLevel,scareVolume);
            savedDisplay=(displayStyle,borderless,performanceMode,renderScale,fpsCap,verticalSync);
            savedInput=(sensitivity,fieldOfView,invertY,toggleLookBack);
            savedAccess=(reducedMotion,headMotion,signalEffects,showControlStrip,largeText);
        }

        private bool TabDirty(SettingsPage tab) => tab switch
        {
            SettingsPage.Audio => savedSound!=(volume,ambienceLevel,effectsLevel,scareVolume),
            SettingsPage.Display => savedDisplay!=(displayStyle,borderless,performanceMode,renderScale,fpsCap,verticalSync),
            SettingsPage.Input => savedInput!=(sensitivity,fieldOfView,invertY,toggleLookBack),
            SettingsPage.Accessibility => savedAccess!=(reducedMotion,headMotion,signalEffects,showControlStrip,largeText),
            _=>false
        };

        private bool OptionsDirty => TabDirty(SettingsPage.Display)||TabDirty(SettingsPage.Audio)||
            TabDirty(SettingsPage.Input)||TabDirty(SettingsPage.Accessibility);

        private void SaveSettings()
        {
            ApplySettings();
            RememberSettings();
            if (playtestMode || automated) return;

            PlayerPrefs.SetFloat(SaveKey + "volume", volume);
            PlayerPrefs.SetFloat(SaveKey + "scares", scareVolume);
            PlayerPrefs.SetFloat(SaveKey + "ambienceLevel", ambienceLevel);
            PlayerPrefs.SetFloat(SaveKey + "effectsLevel", effectsLevel);
            PlayerPrefs.SetInt(SaveKey + "displayStyle", (int)displayStyle);
            SaveFlag("performance", performanceMode);
            SaveFlag("borderless", borderless);
            SaveFlag("verticalSync", verticalSync);
            PlayerPrefs.SetInt(SaveKey + "fpsCap", fpsCap);
            PlayerPrefs.SetInt(SaveKey + "renderScale", renderScale);
            PlayerPrefs.SetInt(SaveKey + "windowedWidth", windowedWidth);
            PlayerPrefs.SetInt(SaveKey + "windowedHeight", windowedHeight);
            PlayerPrefs.SetFloat(SaveKey + "sensitivity", sensitivity);
            PlayerPrefs.SetFloat(SaveKey + "fieldOfView", fieldOfView);
            SaveFlag("invertY", invertY);
            SaveFlag("toggleLookBack", toggleLookBack);
            SaveFlag("motion", reducedMotion);
            PlayerPrefs.SetFloat(SaveKey + "headMotion", headMotion);
            PlayerPrefs.SetFloat(SaveKey + "signalEffects", signalEffects);
            SaveFlag("largeText", largeText);
            SaveFlag("controlStrip", showControlStrip);
            PlayerPrefs.Save();
        }

        private static void SaveFlag(string name, bool value) => PlayerPrefs.SetInt(SaveKey + name, value ? 1 : 0);

        private void ApplySettings()
        {
            bool redrawPause = view == View.Settings && returnView == View.Pause &&
                (player.Filter.Style != displayStyle || player.Filter.PerformanceMode != performanceMode ||
                 player.Filter.RenderScale != renderScale || !Mathf.Approximately(player.Camera.fieldOfView, fieldOfView) ||
                 !Mathf.Approximately(player.Filter.Fidelity, signalEffects * (reducedMotion ? .25f : 1)));
            appliedFrameCap=fpsCap;
            appliedVsync=verticalSync;
            ApplyFramePacing(Application.isFocused);
            ApplyWindowMode();
            ApplyGraphicsSettings();
            ApplyPlayerSettings();
            if (redrawPause) pendingPauseFrame = true;
            AudioListener.volume = volume;
            audioBed.SetMix(ambienceLevel, effectsLevel, scareVolume);
        }

        private void ApplyPlayerSettings()
        {
            player.Filter.Style = displayStyle;
            player.Filter.RenderScale = renderScale;
            player.Filter.Fidelity = signalEffects * (reducedMotion ? .25f : 1);
            player.Camera.fieldOfView = fieldOfView;
            player.InvertY = invertY;
            player.ToggleLookBack = toggleLookBack;
            player.HeadMotion = headMotion;
        }

        private void ApplyFramePacing(bool focused)
        {
            QualitySettings.vSyncCount = focused && appliedVsync && !automated ? 1 : 0;
            Application.targetFrameRate = !focused ? 15 : automated ? FrameLimit : appliedFrameCap;
        }

        private void ApplyWindowMode()
        {
            if (automated) return;
            var mode = borderless ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.fullScreenMode == mode) return;
            Resolution desktop = Screen.currentResolution;
            if (borderless)
            {
                if (!Screen.fullScreen)
                {
                    windowedWidth = Screen.width;
                    windowedHeight = Screen.height;
                }
                Screen.SetResolution(desktop.width, desktop.height, mode);
            }
            else
                Screen.SetResolution(Mathf.Min(windowedWidth, desktop.width), Mathf.Min(windowedHeight, desktop.height), mode);
        }

        private void ResetSettingsPage(SettingsPage page)
        {
            switch (page)
            {
                case SettingsPage.Audio:
                    volume = DefaultMasterVolume;
                    scareVolume = DefaultScareVolume;
                    ambienceLevel = effectsLevel = 1;
                    break;
                case SettingsPage.Display:
                    displayStyle = DisplayStyle.PixelArt;
                    performanceMode = LowEndDefault;
                    borderless = verticalSync = false;
                    fpsCap = FrameLimit;
                    renderScale = 100;
                    break;
                case SettingsPage.Input:
                    sensitivity = 1;
                    fieldOfView = DuctPlayer.DefaultFieldOfView;
                    invertY = toggleLookBack = false;
                    break;
                case SettingsPage.Accessibility:
                    showControlStrip = true;
                    largeText = reducedMotion = false;
                    headMotion = signalEffects = 1;
                    break;
            }
        }
    }
}
