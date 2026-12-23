using System.Collections.Generic;
using MultiArena.Net;
using MultiArena.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MultiArena.App
{
    public abstract class ScreenBase
    {
        protected AppController App { get; private set; }
        protected RectTransform Root { get; private set; }

        public void Attach(AppController app, RectTransform root)
        {
            App = app;
            Root = root;
        }

        public abstract void Build();
        public virtual void OnMessage(JNode msg) { }
        public virtual void Update(float dt) { }
        public virtual void Destroy() { }
    }

    /// <summary>
    /// Entry point. Creates itself in any scene (even an empty one), builds the canvas and runs the screen stack.
    /// Screens: Connect -> Lobby -> Game / EchoPet.
    /// </summary>
    public sealed class AppController : MonoBehaviour
    {
        public static AppController I { get; private set; }

        public readonly ArenaClient Net = new ArenaClient();
        public AudioSource Audio { get; private set; }
        public JNode LastRoom = JNode.Null;
        public string PlayerName = "";
        private int _pendingLeaves; // "leave" requests the server has not confirmed with "left" yet

        private RectTransform _content, _overlay;
        private CanvasGroup _group;
        private ScreenBase _screen;
        private float _fade = 1f, _clock;
        private readonly List<RectTransform> _decor = new List<RectTransform>();
        private readonly List<Vector4> _decorParams = new List<Vector4>(); // baseX, baseY, speed, phase
        private sealed class ToastItem { public RectTransform Rt; public CanvasGroup Group; public float Age; }
        private readonly List<ToastItem> _toasts = new List<ToastItem>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("MultiArena");
            go.AddComponent<AppController>();
        }

        private void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            DontDestroyOnLoad(gameObject);
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            Audio = gameObject.AddComponent<AudioSource>();
            Audio.playOnAwake = false;

            if (Camera.allCamerasCount == 0)
            {
                var cam = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Ui.Bg;
                cam.transform.SetParent(transform, false);
            }
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            // never less than 1280x720 units, so nothing is cut off on wide phones or 4:3 screens
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var bg = Ui.Box(canvasGo.transform, "Background", Color.white);
            bg.sprite = Ui.Gradient;
            bg.raycastTarget = false;
            Ui.Stretch(bg.Rt());
            BuildDecor(canvasGo.transform);
            _content = Ui.NewRect(canvasGo.transform, "Content");
            Ui.Stretch(_content);
            _group = _content.gameObject.AddComponent<CanvasGroup>();
            _overlay = Ui.NewRect(canvasGo.transform, "Overlay");
            Ui.Stretch(_overlay);

            Net.OnMessage += Handle;
            PlayerName = PlayerPrefs.GetString("name", "Player" + Random.Range(100, 999));
            Show(new ConnectScreen());
        }

        private void BuildDecor(Transform parent)
        {
            // large, very faint circles drifting slowly behind everything: depth without distraction
            var specs = new[]
            {
                new Vector4(-520f, 260f, 0.21f, 0.0f), new Vector4(480f, -230f, 0.17f, 1.7f),
                new Vector4(120f, 330f, 0.13f, 3.1f), new Vector4(-380f, -300f, 0.19f, 4.4f),
            };
            var sizes = new[] { 520f, 640f, 360f, 420f };
            var colors = new[]
            {
                new Color(0.35f, 0.45f, 1f, 0.07f), new Color(1f, 0.55f, 0.25f, 0.05f),
                new Color(0.30f, 0.85f, 0.60f, 0.045f), new Color(0.80f, 0.35f, 0.90f, 0.05f),
            };
            for (var i = 0; i < specs.Length; i++)
            {
                var d = Ui.Dot(parent, colors[i], sizes[i]);
                _decor.Add(d.Rt());
                _decorParams.Add(specs[i]);
                Ui.At(d.Rt(), new Vector2(specs[i].x, specs[i].y), new Vector2(sizes[i], sizes[i]));
            }
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            _clock += dt;
            Net.Pump();
            _screen?.Update(dt);

            // screen transition: quick fade + gentle slide up
            if (_fade < 1f)
            {
                _fade = Mathf.Min(1f, _fade + dt / 0.22f);
                var e = Mathf.SmoothStep(0f, 1f, _fade);
                _group.alpha = e;
                _content.anchoredPosition = new Vector2(0f, -18f * (1f - e));
            }

            for (var i = 0; i < _decor.Count; i++)
            {
                var p = _decorParams[i];
                _decor[i].anchoredPosition = new Vector2(p.x + Mathf.Sin(_clock * p.z + p.w) * 70f, p.y + Mathf.Cos(_clock * p.z * 0.8f + p.w) * 45f);
            }

            for (var i = _toasts.Count - 1; i >= 0; i--)
            {
                var t = _toasts[i];
                t.Age += dt;
                var a = Mathf.Min(1f, t.Age * 6f) * Mathf.Min(1f, (3.2f - t.Age) * 3f);
                t.Group.alpha = Mathf.Clamp01(a);
                t.Rt.anchoredPosition = new Vector2(0f, 46f + Mathf.Min(1f, t.Age * 6f) * 14f);
                if (t.Age >= 3.2f)
                {
                    Destroy(t.Rt.gameObject);
                    _toasts.RemoveAt(i);
                }
            }
        }

        /// <summary>Short message at the bottom of the screen. Replaces any toast already showing.</summary>
        public void Toast(string message, bool error = false)
        {
            ClearToasts();
            var card = Ui.Card(_overlay, "Toast", error ? new Color(0.55f, 0.13f, 0.17f, 0.97f) : new Color(0.16f, 0.19f, 0.34f, 0.97f));
            var rt = card.Rt();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(Mathf.Clamp(message.Length * 12f + 70f, 260f, 900f), 52f);
            var label = Ui.Label(card.transform, message, 20, Color.white);
            Ui.Stretch(label.Rt(), 8);
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            _toasts.Add(new ToastItem { Rt = rt, Group = group });
        }

        private void ClearToasts()
        {
            foreach (var old in _toasts) Destroy(old.Rt.gameObject);
            _toasts.Clear();
        }

        private void OnDestroy()
        {
            if (I == this) Net.Close();
        }

        private void OnApplicationQuit() => Net.Close();

        public void Show(ScreenBase screen)
        {
            // the lobby is useless offline (Mochi keeps running after a disconnect, then returns here)
            if (screen is LobbyScreen && !Net.Connected) screen = new ConnectScreen("Connection to the server was lost");
            if (screen is GameScreen) ClearToasts(); // "Looking for a match..." must not cover the board
            _screen?.Destroy();
            Ui.Clear(_content);
            _screen = screen;
            _fade = 0f;
            _group.alpha = 0f;
            screen.Attach(this, _content);
            screen.Build();
        }

        /// <summary>Leaves the current room. Messages about it that are still in flight are ignored until the server confirms.</summary>
        public void LeaveRoom()
        {
            if (!Net.Connected) return;
            _pendingLeaves++;
            LastRoom = JNode.Null;
            Net.Send("t", "leave");
        }

        private void Handle(JNode msg)
        {
            var t = msg["t"].Str;
            if (t == "_connected" || t == "_disconnected") _pendingLeaves = 0;
            if (_pendingLeaves > 0)
            {
                // TCP keeps order: everything that arrives before "left" belongs to the room we already left.
                if (t == "room" || t == "state" || t == "forfeit" || t == "aborted") return;
                if (t == "left") _pendingLeaves--;
            }
            if (t == "room") LastRoom = msg;
            if (t == "_disconnected" && !(_screen is ConnectScreen) && !(_screen is EchoPetScreen))
            {
                Show(new ConnectScreen("Disconnected: " + msg["msg"].Str));
                return;
            }
            _screen?.OnMessage(msg);
        }

        public List<string> RoomPlayers()
        {
            var l = new List<string>();
            foreach (var p in LastRoom["players"]) l.Add(p.Str);
            return l;
        }
    }
}
