using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Disposable Canvas, pointer and typography fixtures shared by current regression checks.
/// </summary>
public static class BeachValidationUI
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Invoke(object owner, string method) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, null);

    private static T Single<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

    internal static void InspectTypography(Transform panel, string state, ref int count, List<string> report)
    {
        foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>(false))
        {
            text.ForceMeshUpdate();
            count++;
            var rect = text.rectTransform.rect;
            bool outside = text.textInfo.characterInfo.Take(text.textInfo.characterCount).Any(c => c.isVisible && (c.bottomLeft.x < rect.xMin - 1f || c.topRight.x > rect.xMax + 1f || c.bottomLeft.y < rect.yMin - 1f || c.topRight.y > rect.yMax + 1f));
            if (text.isTextOverflowing || outside)
            {
                report.Add(state + " " + text.transform.parent.name + "/" + text.name + " rect=" + rect.size + " font=" + text.fontSize + " content=" + text.text.Replace("\n", "|"));
            }
        }
    }

    internal sealed class Fixture : IDisposable
    {
        private readonly Scene original;
        private readonly Scene scene;
        private readonly Canvas[] sourceCanvases;
        private readonly bool[] canvasEnabled;
        private readonly CursorLockMode cursor;
        private readonly bool cursorVisible;
        private readonly bool mouseSimulation;
        private readonly float previousTimeScale;
        public readonly GameObject Root;
        public readonly Camera Camera;
        public readonly Canvas Canvas;
        public readonly RectTransform Safe;
        public readonly EventSystem Events;

        public RenderTexture Texture { get; private set; }

        public Fixture(bool hub)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
            original = SceneManager.GetActiveScene();
            cursor = Cursor.lockState;
            cursorVisible = Cursor.visible;
            mouseSimulation = Input.simulateMouseWithTouches;
            previousTimeScale = Time.timeScale;
            var sourceScene = SceneManager.GetSceneByPath(hub ? BeachEditorAssets.HubScene : BeachEditorAssets.BattleScene);
            var source = hub ? Single<BeachMainMenu>(sourceScene).gameObject : Single<BeachRunUI>(sourceScene).gameObject;
            sourceCanvases = UnityEngine.Object.FindObjectsOfType<Canvas>(true).Where(c => c.isRootCanvas).ToArray();
            canvasEnabled = sourceCanvases.Select(c => c.enabled).ToArray();
            foreach (var canvas in sourceCanvases)
            {
                canvas.enabled = false;
            }

            try
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            }
            catch
            {
                for (int i = 0; i < sourceCanvases.Length; i++)
                {
                    sourceCanvases[i].enabled = canvasEnabled[i];
                }

                throw;
            }

            SceneManager.SetActiveScene(scene);
            Root = UnityEngine.Object.Instantiate(source);
            Root.name = "Phone UI disposable fixture";
            Canvas = Root.GetComponent<Canvas>();
            Canvas.enabled = true;
            Camera = new GameObject("Phone preview camera").AddComponent<Camera>();
            var sourceCamera = sourceScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First();
            Camera.CopyFrom(sourceCamera);
            Camera.transform.SetPositionAndRotation(sourceCamera.transform.position, sourceCamera.transform.rotation);
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = Camera;
            Canvas.planeDistance = Camera.nearClipPlane + 0.3f;
            Safe = (RectTransform)Root.transform.Find("SafeArea");
            // PointerEventData holds this fixture's EventSystem directly; Edit Mode does not register it globally.
            Events = new GameObject("Phone preview events").AddComponent<EventSystem>();
        }

        public void Resize(int width, int height, Rect safePixels)
        {
            Camera.targetTexture = null;
            if (Texture != null)
            {
                Texture.Release();
                UnityEngine.Object.DestroyImmediate(Texture);
            }

            Texture = new RenderTexture(width, height, 24);
            Camera.targetTexture = Texture;
            Camera.aspect = width / (float)height;
            // In Edit Mode there is no frame loop to refresh the native root-canvas pixel rectangle.
            Canvas.renderMode = RenderMode.WorldSpace;
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = Camera;
            Invoke(Root.GetComponent<CanvasScaler>(), "Handle");
            Canvas.ForceUpdateCanvases();
            Safe.anchorMin = new Vector2(safePixels.xMin / width, safePixels.yMin / height);
            Safe.anchorMax = new Vector2(safePixels.xMax / width, safePixels.yMax / height);
            Safe.offsetMin = Safe.offsetMax = Vector2.zero;
            Layout();
        }

        public void Layout()
        {
            Canvas.ForceUpdateCanvases();
            var hud = Root.GetComponent<BeachHUDLayout>();
            if (hud != null)
            {
                Invoke(hud, "LateUpdate");
            }

            var cards = Root.GetComponent<BeachMobilePanelLayout>();
            if (cards != null)
            {
                Invoke(cards, "LateUpdate");
            }

            foreach (var modal in Root.GetComponentsInChildren<BeachFullScreenModal>(true))
            {
                modal.Refresh();
            }

            foreach (var touch in Root.GetComponentsInChildren<BeachTouchHitArea>(true))
            {
                touch.Refresh();
            }

            Canvas.ForceUpdateCanvases();
        }

        public Rect Pixels(RectTransform item)
        {
            var corners = new Vector3[4];
            item.GetWorldCorners(corners);
            Vector2 low = RectTransformUtility.WorldToScreenPoint(Camera, corners[0]);
            Vector2 high = RectTransformUtility.WorldToScreenPoint(Camera, corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        public PointerEventData Pointer(int id, Vector2 point) => new PointerEventData(Events) {
            pointerId = id,
            button = PointerEventData.InputButton.Left,
            position = point,
            pointerPressRaycast = new RaycastResult {
                module = Root.GetComponent<GraphicRaycaster>()
            }
        };

        public GameObject Raycast(Vector2 point)
        {
            var hits = new List<RaycastResult>();
            foreach (var raycaster in Root.GetComponentsInChildren<GraphicRaycaster>())
            {
                raycaster.Raycast(Pointer(90, point), hits);
            }

            return hits.OrderByDescending(h => h.sortingOrder).ThenByDescending(h => h.depth).ThenBy(h => h.distance).Select(h => h.gameObject).FirstOrDefault();
        }

        public void Dispose()
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            if (Texture != null)
            {
                Texture.Release();
                UnityEngine.Object.DestroyImmediate(Texture);
            }

            for (int i = 0; i < sourceCanvases.Length; i++)
            {
                sourceCanvases[i].enabled = canvasEnabled[i];
            }

            Input.simulateMouseWithTouches = mouseSimulation;
            Cursor.lockState = cursor;
            Cursor.visible = cursorVisible;
            Time.timeScale = previousTimeScale;
        }
    }
}
