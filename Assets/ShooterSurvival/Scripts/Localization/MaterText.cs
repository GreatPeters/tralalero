using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public static class MaterText
{
    public const string SourcePath = "Assets/ShooterSurvival/GameData/Editor/MasterText.xlsx";
    public const string ResourcePath = "GameData/MaterText";
    private static MaterTextCatalog catalog;
    private static bool attemptedLoad;
    private static LoadingTipDefinition[] loadingTips = Array.Empty<LoadingTipDefinition>();
    public static LoadingTipDefinition[] LoadingTips { get { if (!attemptedLoad) Reload(); return loadingTips; } }
    public static event Action Changed;
    public static string Language => LocalizationSettings.SelectedLocale != null ? LocalizationSettings.SelectedLocale.Identifier.Code : "ko";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        catalog = null; attemptedLoad = false; loadingTips = Array.Empty<LoadingTipDefinition>(); Changed = null;
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    private static void OnLocaleChanged(Locale _) => Changed?.Invoke();
    public static void Reload()
    {
        var data = Resources.Load<TextAsset>(ResourcePath);
        if (data == null) { catalog = null; attemptedLoad = true; return; }
        // Construct before assignment so malformed data cannot replace a valid catalog.
        var document = JsonUtility.FromJson<MaterTextDocument>(data.text);
        var replacement = new MaterTextCatalog(document);
        loadingTips = document.loadingTips ?? Array.Empty<LoadingTipDefinition>();
        catalog = replacement; attemptedLoad = true; Changed?.Invoke();
    }

    private static MaterTextCatalog Catalog { get { if (!attemptedLoad) Reload(); return catalog; } }
    public static string Get(string id, string fallback = "", params object[] arguments)
        => Catalog?.Get(id, Language, fallback, arguments) ?? fallback;
    public static string Localize(string source) => Catalog?.Resolve(source, Language) ?? source ?? "";
    public static string Original(TMP_Text text)
    {
        if (text == null) return "";
        var binding = text.GetComponent<MaterTextBinding>();
        return binding != null ? binding.Source : text.text;
    }
    public static string SetUserText(TMP_Text target, string value)
    {
        if (target == null) return value;
        var binding = target.GetComponent<MaterTextBinding>();
        if (binding != null) binding.enabled = false;
        MaterTextFontSupport.EnsureCharacters(target, value);
        target.text = value;
        return value;
    }
    public static string Format(string source, params object[] arguments)
    {
        if (TryResolve(source, out var id, out _)) return Get(id, source, arguments);
        return MaterTextCatalog.FormatSlots(source, arguments);
    }
    public static bool TryResolve(string source, out string id, out object[] arguments)
    {
        var table = Catalog;
        if (table != null) return table.TryResolve(source, out id, out arguments);
        id = null; arguments = Array.Empty<object>(); return false;
    }

    public static string Set(TMP_Text target, string source)
    {
        if (target == null) return source;
        if (!Application.isPlaying) { target.text = source; return source; }
        var binding = target.GetComponent<MaterTextBinding>();
        if (binding == null && (string.IsNullOrEmpty(source) || !source.Any(char.IsLetter))) { target.text = source; return source; }
        if (binding == null) binding = target.gameObject.AddComponent<MaterTextBinding>();
        return binding.SetSource(source);
    }

    public static void SetId(TMP_Text target, string id, string source, string suffix = "")
    {
        if (target == null) return;
        var binding = target.GetComponent<MaterTextBinding>() ?? target.gameObject.AddComponent<MaterTextBinding>();
        binding.SetId(source, id, suffix);
        binding.enabled = true;
    }

    public static string Set(UnityEngine.UI.Text target, string source)
    {
        if (target == null) return source;
        if (!Application.isPlaying) { target.text = source; return source; }
        var binding = target.GetComponent<MaterTextBinding>();
        if (binding == null && (string.IsNullOrEmpty(source) || !source.Any(char.IsLetter))) { target.text = source; return source; }
        if (binding == null) binding = target.gameObject.AddComponent<MaterTextBinding>();
        return binding.SetSource(source);
    }

    public static string SetFormat(TMP_Text target, string source, params object[] arguments)
    {
        if (target == null) return Format(source, arguments);
        if (!Application.isPlaying) { target.text = Format(source, arguments); return target.text; }
        var binding = target.GetComponent<MaterTextBinding>();
        if (binding == null) binding = target.gameObject.AddComponent<MaterTextBinding>();
        return binding.SetTemplate(source, arguments);
    }

    // Preserve each authored block so a trailing result note cannot become a numeric argument.
    public static string SetParts(TMP_Text target, params string[] sources)
    {
        string source = string.Concat(sources);
        if (target == null) return source;
        if (!Application.isPlaying) { target.text = source; return source; }
        var binding = target.GetComponent<MaterTextBinding>();
        if (binding == null) binding = target.gameObject.AddComponent<MaterTextBinding>();
        return binding.SetParts(sources);
    }

    public static string SetFormat(UnityEngine.UI.Text target, string source, params object[] arguments)
    {
        if (target == null) return Format(source, arguments);
        if (!Application.isPlaying) { target.text = Format(source, arguments); return target.text; }
        var binding = target.GetComponent<MaterTextBinding>();
        if (binding == null) binding = target.gameObject.AddComponent<MaterTextBinding>();
        return binding.SetTemplate(source, arguments);
    }
}
