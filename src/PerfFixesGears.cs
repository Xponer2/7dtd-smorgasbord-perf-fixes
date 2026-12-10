// Smorgasbord Perf Fixes: the page in the in-game Mods menu (Gears). Built as its own small DLL
// (SmorgasbordPerfFixes.Gears.dll): a DLL that refers to an assembly which is not there is not loaded by the game at all,
// so the main DLL does not refer to Gears. Where Gears is not installed, this DLL is skipped and settings.ini works as
// before. The page (ModSettings.xml next to the DLL) shows settings.ini's values and a change made there is written to
// settings.ini (Measure.SetFromMenu): the values are kept in one place only, and a change to the file, Ctrl+Shift+O or
// the console command shows on the page too (Measure.MenuRefresh).
using System;
using System.Collections.Generic;
using GearsAPI.Settings;
using GearsAPI.Settings.Global;
using GearsAPI.Settings.World;

public class PerfFixesGears : IGearsModApi
{
    static readonly Dictionary<string, IGlobalValueSetting<bool>> settings = new Dictionary<string, IGlobalValueSetting<bool>>();
    static bool showing;

    public void InitMod(IGearsMod modInstance) { }

    public void OnGlobalSettingsLoaded(IModGlobalSettings modSettings)
    {
        settings.Clear();
        foreach (IGlobalModSetting s in modSettings.GetAllGlobalSettings())
        {
            IGlobalValueSetting<bool> b = s as IGlobalValueSetting<bool>;
            if (b == null || settings.ContainsKey(s.Name)) continue;
            settings[s.Name] = b;
            b.OnValueChanged += Changed;
        }
        Measure.MenuRefresh = Show;
        Show();
        Measure.MenuAttached(settings.Count);
    }

    public void OnWorldSettingsLoaded(IModWorldSettings worldSettings) { }

    // the page -> settings.ini
    static void Changed(IValueModSetting<bool> setting, bool value)
    {
        if (showing || setting == null) return;
        Measure.SetFromMenu(setting.Name, value);
    }

    // settings.ini -> the page
    static void Show()
    {
        showing = true;
        try
        {
            foreach (KeyValuePair<string, IGlobalValueSetting<bool>> kv in settings)
            {
                bool v = Measure.Get(kv.Key);
                IGlobalValueSetting<bool> s = kv.Value;
                if (s.SettingValue == v && s.SelectedValue == v) continue;
                s.SettingValue = v;
                s.SelectedValue = v;
                s.RefreshUI();
            }
        }
        finally { showing = false; }
    }
}
