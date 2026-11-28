using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

[Serializable] public sealed class StudioCharacter
{
    public int schemaVersion = 1;
    public string id, displayName = "New character", race = "Human Female 3.0", umaDefinition = "";
}
public sealed class StudioApp : MonoBehaviour
{
    StudioCharacter character;
    VisualElement root, content;
    Label status;
    TextField nameField;
    PanelSettings panel;
    StudioAvatar preview;
    int generation;
    string Folder => Path.Combine(Application.persistentDataPath, "Characters");
    void Awake()
    {
        Directory.CreateDirectory(Folder);
        panel = ScriptableObject.CreateInstance<PanelSettings>();
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1440, 900);
        var doc = gameObject.AddComponent<UIDocument>();
        doc.panelSettings = panel;
        root = doc.rootVisualElement;
        root.style.flexGrow = 1;
        root.style.backgroundColor = new Color(.075f,.09f,.12f);
        root.style.color = Color.white;
        root.style.paddingLeft = 24; root.style.paddingRight = 24;
        var title = new Label("FAR AWAY HOME  /  CHARACTER STUDIO");
        title.style.fontSize = 26; title.style.marginTop = 20; title.style.marginBottom = 20; root.Add(title);
        var body = new VisualElement(); body.style.flexDirection = FlexDirection.Row; body.style.flexGrow = 1; root.Add(body);
        var nav = new VisualElement(); nav.style.width = 220; body.Add(nav);
        AddButton(nav, "Projects", Projects);
        AddButton(nav, "New female", () => New("Human Female 3.0"));
        AddButton(nav, "New male", () => New("Human Male 3.0"));
        AddButton(nav, "Appearance", Appearance);
        foreach (var module in new[]{"Animation", "Combat", "Vehicles", "Behavior", "Testing Academy"})
        { var b = new Button { text = module + " (not implemented)" }; b.SetEnabled(false); nav.Add(b); }
        content = new VisualElement(); content.style.flexGrow = 1; content.style.paddingLeft = 24; body.Add(content);
        status = new Label("Local projects: " + Folder); root.Add(status);
        preview = gameObject.AddComponent<StudioAvatar>();
        Projects();
    }
    static void AddButton(VisualElement parent, string label, Action action)
    { var b = new Button(action) { text = label }; b.style.backgroundColor = new Color(.16f,.21f,.28f); b.style.color = Color.white; b.style.marginBottom = 5; b.style.height = 36; parent.Add(b); }
    void New(string race)
    { character = new StudioCharacter { id = Guid.NewGuid().ToString("N"), race = race }; OpenCharacter(); }
    void Projects()
    {
        generation++; content.Clear(); content.Add(new Label("CHARACTER PROJECTS"));
        foreach (var file in Directory.GetFiles(Folder, "*.json"))
        {
            string path = file;
            AddButton(content, Path.GetFileNameWithoutExtension(path), () => {
                try { var loaded = JsonUtility.FromJson<StudioCharacter>(File.ReadAllText(path)); if (loaded == null || loaded.schemaVersion != 1 || !Guid.TryParseExact(loaded.id,"N",out _)) throw new Exception("Invalid project"); character = loaded; OpenCharacter(); }
                catch(Exception e) { status.text = e.Message; }
            });
        }
    }
    void OpenCharacter() { preview.Open(character); Appearance(); }
    void Appearance()
    {
        content.Clear();
        if (character == null) { content.Add(new Label("Create or open a character first.")); return; }
        content.Add(new Label("CHARACTER PROFILE"));
        nameField = new TextField("Name") { value = character.displayName }; content.Add(nameField);
        nameField.RegisterValueChangedCallback(e => character.displayName = e.newValue);
        content.Add(new Label("Race: " + character.race));
        var split = new VisualElement(); split.style.flexDirection = FlexDirection.Row; split.style.flexGrow = 1; content.Add(split);
        var viewport = new Image { image = preview.Texture, scaleMode = ScaleMode.ScaleToFit };
        viewport.style.flexGrow = 1; viewport.style.minWidth = 300; viewport.style.backgroundColor = new Color(.12f,.15f,.19f); split.Add(viewport);
        viewport.RegisterCallback<PointerDownEvent>(e => viewport.CapturePointer(e.pointerId));
        viewport.RegisterCallback<PointerUpEvent>(e => viewport.ReleasePointer(e.pointerId));
        viewport.RegisterCallback<PointerMoveEvent>(e => { if (viewport.HasPointerCapture(e.pointerId)) preview.Orbit(e.deltaPosition.x); });
        viewport.RegisterCallback<WheelEvent>(e => preview.Zoom(e.delta.y));
        var controls = new ScrollView(); controls.style.width = 330; split.Add(controls);
        var token = ++generation;
        StartCoroutine(Populate(controls, token));
        AddButton(content, "Save project", Save);
        var export = new Button { text = "Export to game (requires UMA integration)" }; export.SetEnabled(false); content.Add(export);
    }
    System.Collections.IEnumerator Populate(VisualElement controls, int token)
    {
        for (int i=0;i<120 && token==generation;i++) { var dna=preview.DNA(); if(dna!=null && dna.Count>0) { foreach(var pair in dna) { string key=pair.Key; var slider=new Slider(key,0,1){value=pair.Value}; controls.Add(slider); slider.RegisterValueChangedCallback(e=>preview.SetDNA(key,e.newValue)); } yield break; } if(!preview.Available) break; yield return new WaitForSeconds(.25f); }
        if(token==generation) controls.Add(new Label("Avatar unavailable. Check UMA setup and Unity Console."));
    }
    void Save()
    {
        try { if(preview.Available) character.umaDefinition = preview.Definition(); File.WriteAllText(Path.Combine(Folder, character.id + ".json"), JsonUtility.ToJson(character,true)); status.text = "Saved " + character.displayName; }
        catch(Exception e) { status.text = e.Message; }
    }
    void OnDestroy() { if (panel) Destroy(panel); }
}
