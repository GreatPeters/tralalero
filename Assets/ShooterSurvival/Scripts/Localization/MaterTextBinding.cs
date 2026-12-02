using System;
using System.Linq;
using TMPro;
using UnityEngine;

// Saved static labels and runtime setters share one locale-refresh path.
// User/account names are deliberately never passed to this component.
[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public sealed class MaterTextBinding : MonoBehaviour
{
    [SerializeField, TextArea] private string source;
    [SerializeField] private string textId;
    private TMP_Text label;
    private UnityEngine.UI.Text legacy;
    private object[] arguments = Array.Empty<object>();
    private bool sourceAssigned;
    private string lastRendered;
    private string suffix;
    private string[] parts;
    private bool templateMode;
    public string Source => source;

    public void Configure(string original, string id)
    {
        source = original; textId = id; sourceAssigned = true;
        // An explicit identity replaces prior formatting state, even when its source text is unchanged.
        templateMode = false; parts = null; arguments = Array.Empty<object>(); lastRendered = null; suffix = null;
    }

    internal void SetId(string original, string id, string literalSuffix)
    {
        Configure(original, id);
        suffix = literalSuffix;
        RefreshText();
    }

    private void Awake() { label = GetComponent<TMP_Text>(); legacy = GetComponent<UnityEngine.UI.Text>(); }
    private void Start() { if (Application.isPlaying) Refresh(); }
    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        MaterText.Changed += Refresh;
        Refresh();
    }
    private void OnDisable() => MaterText.Changed -= Refresh;

    public string SetSource(string value)
    {
        value ??= "";
        if (!string.IsNullOrEmpty(suffix)) { suffix = null; lastRendered = null; }
        if (lastRendered != null && !templateMode && parts == null && sourceAssigned && source == value &&
            (label != null ? label.text : legacy != null ? legacy.text : null) == lastRendered) return lastRendered;
        if (templateMode || parts != null || !sourceAssigned || source != value)
        {
            templateMode = false; parts = null; suffix = null; sourceAssigned = true; source = value;
            MaterText.TryResolve(source, out textId, out arguments);
        }
        return RefreshText();
    }

    private void Refresh() => RefreshText();
    public string SetTemplate(string value, object[] values)
    {
        templateMode = true; parts = null; suffix = null; sourceAssigned = true; source = value;
        MaterText.TryResolve(source, out textId, out _);
        arguments = values ?? Array.Empty<object>();
        return RefreshText();
    }
    public string SetParts(string[] values)
    {
        templateMode = false; suffix = null; parts = values ?? Array.Empty<string>(); source = string.Concat(parts); sourceAssigned = true;
        textId = null; arguments = Array.Empty<object>();
        return RefreshText();
    }
    private string RefreshText()
    {
        if (label == null) label = GetComponent<TMP_Text>();
        if (legacy == null) legacy = GetComponent<UnityEngine.UI.Text>();
        // SetTemplate's caller owns its values even when the workbook has no row yet.
        if (!templateMode && parts == null && string.IsNullOrEmpty(textId)) MaterText.TryResolve(source, out textId, out arguments);
        string value = parts != null ? string.Concat(parts.Select(MaterText.Localize)) : string.IsNullOrEmpty(textId)
            ? arguments.Length > 0 ? MaterText.Format(source, arguments) : MaterText.Localize(source)
            : MaterText.Get(textId, source, arguments);
        if (!string.IsNullOrEmpty(suffix)) value += suffix;
        if (label != null) { MaterTextFontSupport.EnsureCharacters(label, value); label.text = value; }
        else if (legacy != null) legacy.text = value;
        lastRendered = value;
        return value;
    }
}
