#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VAGeneratorWiring;

public static class GeneratorUIValidation
{
    static int assertions, commands;
    static GeneratorModel model;
    static GeneratorWiringUI ui;
    static GeneratorResult lastResult;
    static Camera camera;
    static RenderTexture texture;
    static string output = @"C:\Users\Efeak\Documents\ChatGPT\VA Grind\outputs\VAGeneratorWiring";
    static void Check(bool okay, string message)
    { if (!okay) throw new Exception(message); assertions++; Debug.Log("GENERATOR UI CHECK: " + message); }

    public static void Run()
    {
        try
        {
            model = new GeneratorModel("generator-test", "ui-validation");
            ui = new GameObject("UI Test").AddComponent<GeneratorWiringUI>();
            ui.Connected += Connect;
            ui.SetSnapshot(model.Snapshot);
            ui.Show();
            Check(ui.IsOpen, "Panel opens");
            Check(UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length == 1, "Exactly one EventSystem");
            Check(EventSystem.current.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() != null, "New Input System UI module");

            camera = new GameObject("UI Render Camera").AddComponent<Camera>();
            texture = new RenderTexture(960, 600, 24, RenderTextureFormat.ARGB32);
            texture.Create(); camera.targetTexture = texture;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(13, 20, 23, 255);
            camera.nearClipPlane = .01f; camera.farClipPlane = 100;
            var canvas = ui.GetComponentInChildren<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera; canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            camera.Render();

            Click("Wire 01  RED"); Click("Terminal B");
            Check(commands == 0, "Cannot wire without installed parts");
            Apply(GeneratorCommandKind.InstallFuse); Apply(GeneratorCommandKind.InstallSpool);
            ui.SetSnapshot(model.Snapshot);
            Click("Wire 01  RED"); Click("Terminal A");
            Check(commands == 1 && lastResult == GeneratorResult.WrongWire, "Click wiring reaches authoritative wrong-wire validation");
            Check(model.Snapshot.connections.All(x => x == -1), "Wrong click leaves every connection reset");
            Click("Wire 01  RED"); Click("Terminal B");
            Check(model.Snapshot.connections[0] == 1, "Click-select connects red to B");

            Drag("Wire 02  BLUE", "Terminal C");
            Check(model.Snapshot.connections[1] == 2, "Drag/drop connects blue to C");
            SavePreview("Preview_Wiring.png");
            Drag("Wire 03  YELLOW", "Terminal B");
            Check(lastResult == GeneratorResult.WrongWire && model.Snapshot.connections.All(x => x == -1), "Wrong drag resets existing authoritative routes");
            Drag("Wire 01  RED", "Terminal B"); Drag("Wire 02  BLUE", "Terminal C"); Drag("Wire 03  YELLOW", "Terminal A");
            Check(model.Snapshot.wiringComplete, "All three drag/drop routes solve the circuit");
            int committed = commands;
            Drag("Wire 01  RED", "Terminal A");
            Check(commands == committed, "Completed circuit ignores further drag edits");
            Check(!ui.GetComponentsInChildren<GeneratorWireGraphic>(true).Single(x => x.name == "Dragged Wire").gameObject.activeSelf, "Drag ghost is cleared after release");
            SavePreview("Preview_Wiring_Complete.png");

            int closeEvents = 0;
            ui.Closed += () => { closeEvents++; ui.Hide(); };
            Find("Close").GetComponent<Button>().onClick.Invoke();
            Check(closeEvents == 1 && !ui.IsOpen, "Close button returns ownership through Closed and hides the panel");
            ui.Show(); ui.Hide();
            Check(closeEvents == 1 && !ui.IsOpen, "Programmatic Hide is silent and idempotent");
            ui.Show(); ui.enabled = false;
            Check(closeEvents == 2 && !ui.IsOpen, "Disabling an open panel emits close for input release");
            File.WriteAllText(Path.Combine(output, "Validation", "UI_Validation.json"), "{\n  \"passed\": true,\n  \"assertions\": " + assertions + ",\n  \"commandsThroughUI\": " + commands + ",\n  \"unity\": \"" + Application.unityVersion + "\",\n  \"mode\": \"Sandbox Editor ExecuteEvents and camera render; not full game Play Mode\"\n}");
            Debug.Log("GENERATOR_UI_VALIDATION_PASS assertions=" + assertions);
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Directory.CreateDirectory(Path.Combine(output, "Validation"));
            File.WriteAllText(Path.Combine(output, "Validation", "UI_Validation_Failed.txt"), error.ToString());
            EditorApplication.Exit(1);
        }
    }

    static void Apply(GeneratorCommandKind kind, int wire = 0, int terminal = 0)
    {
        var s = model.Snapshot;
        lastResult = model.Apply(new GeneratorRequest { puzzleId = s.puzzleId, sessionId = s.sessionId, expectedRevision = s.revision, kind = kind, wire = wire, terminal = terminal }, "player-a", 1, true, true);
    }

    static void Connect(int wire, int terminal)
    { commands++; Apply(GeneratorCommandKind.Connect, wire, terminal); ui.SetSnapshot(model.Snapshot); }
    static GameObject Find(string name) => ui.GetComponentsInChildren<Transform>(true).Single(x => x.name == name).gameObject;
    static PointerEventData Pointer(GameObject target)
    {
        var pos = RectTransformUtility.WorldToScreenPoint(camera, target.transform.position);
        return new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = pos,
            pointerPressRaycast = new RaycastResult { module = ui.GetComponentInChildren<GraphicRaycaster>(), gameObject = target } };
    }

    static void Click(string target)
    { var go = Find(target); ExecuteEvents.Execute(go, Pointer(go), ExecuteEvents.pointerClickHandler); }
    static void Drag(string from, string to)
    {
        var source = Find(from); var destination = Find(to); var data = Pointer(source);
        data.pointerDrag = source;
        ExecuteEvents.Execute(source, data, ExecuteEvents.beginDragHandler);
        data.position = RectTransformUtility.WorldToScreenPoint(camera, destination.transform.position);
        ExecuteEvents.Execute(source, data, ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(destination, data, ExecuteEvents.dropHandler);
        ExecuteEvents.Execute(source, data, ExecuteEvents.endDragHandler);
    }

    static void SavePreview(string filename)
    {
        Directory.CreateDirectory(Path.Combine(output, "Validation"));
        Canvas.ForceUpdateCanvases(); camera.Render();
        var previous = RenderTexture.active; RenderTexture.active = texture;
        var pixels = new Texture2D(960, 600, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0, 0, 960, 600), 0, 0); pixels.Apply();
        File.WriteAllBytes(Path.Combine(output, filename), pixels.EncodeToPNG());
        RenderTexture.active = previous;
        UnityEngine.Object.DestroyImmediate(pixels);
    }
}

#endif
