using MultiArena.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.App
{
    /// <summary>
    /// "Mochi the Echo Fox": an original offline virtual pet. Mochi repeats what you say in a squeaky voice
    /// (microphone record -> pitched playback), gets hungry, wants pets and needs sleep. Stats persist between sessions.
    /// Animation: breathing, blinking, wandering eyes, ear twitches, mood-driven face and tail, hops, yawns,
    /// eating with crumbs, petting with hearts, sleeping with floating Zs, and sound rings while listening.
    /// </summary>
    public sealed class EchoPetScreen : ScreenBase
    {
        private const string KeyHunger = "mochi.hunger", KeyHappy = "mochi.happy", KeyEnergy = "mochi.energy", KeyTime = "mochi.time";
        private const int RecordSeconds = 3, RecordHz = 16000;

        private static readonly Color Orange = new Color(0.96f, 0.56f, 0.20f);
        private static readonly Color Cream = new Color(1f, 0.93f, 0.80f);
        private static readonly Color Dark = new Color(0.15f, 0.10f, 0.10f);

        private float _hunger = 80f, _happy = 80f, _energy = 80f; // 0..100, higher is better

        // body parts
        private RectTransform _fox, _headRt, _tailRt, _earL, _earR, _browL, _browR, _pupilL, _pupilR, _cookie, _speech, _moon, _sun;
        private Image _body, _head, _mouthOpen, _smile, _lidL, _lidR, _eyeL, _eyeR, _night, _cheekL, _cheekR, _eyeCloseL, _eyeCloseR;
        private Text _say, _statusText;
        private Image _barHunger, _barHappy, _barEnergy;
        private ParticleLayer _fx;

        // animation state
        private float _t, _blinkIn = 2.5f, _squeak, _saveIn = 5f;
        private float _hopT = -1f, _nextHop = 6f, _earTwitch, _nextTwitch = 3f, _yawn, _nextYawn = 20f;
        private float _eat, _pet, _grumble, _zIn, _heartIn, _ringIn, _chew, _speechT;
        private float _lookX, _lookY, _lookTx, _lookTy, _nextLook = 1f;
        private float _dayBlend; // 0 day .. 1 night
        private bool _sleeping, _recording, _talking;
        private float _recordLeft, _talkLeft;
        private AudioClip _recorded;
        private readonly float[] _samples = new float[256];

        public override void Build()
        {
            Load();
            BuildScene();
            BuildFox();
            _fx = new ParticleLayer(Root);

            // header
            var back = Ui.Btn(Root, "< Lobby", Ui.PanelLight, () => { Save(); StopAudio(); App.Show(new LobbyScreen()); }, 20);
            Ui.Anchored(back.Rt(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -66), new Vector2(150, -20));
            var title = Ui.Label(Root, "Mochi the Fox", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.At(title.Rt(), new Vector2(0, 322), new Vector2(500, 50));
            _statusText = Ui.Label(Root, "", 18, new Color(1, 1, 1, 0.75f));
            Ui.At(_statusText.Rt(), new Vector2(0, 288), new Vector2(500, 26));

            // speech bubble
            var bubble = Ui.Card(Root, "Speech", new Color(1f, 1f, 1f, 0.96f));
            _speech = bubble.Rt();
            Ui.At(_speech, new Vector2(250, 120), new Vector2(330, 84));
            var tail = Ui.Tri(bubble.transform, new Color(1f, 1f, 1f, 0.96f), 26, 22);
            tail.Rt().anchoredPosition = new Vector2(-110, -50);
            _say = Ui.Label(bubble.transform, "Hi! Press Talk and say something.", 20, new Color(0.15f, 0.15f, 0.25f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Stretch(_say.Rt(), 12);

            // stats as pills (left)
            _barHunger = Bar("Food", 0, Ui.Good);
            _barHappy = Bar("Joy", 1, new Color(1f, 0.45f, 0.60f));
            _barEnergy = Bar("Energy", 2, new Color(0.40f, 0.60f, 0.95f));

            // actions
            Action("Feed", 0, Ui.Good, Feed);
            Action("Pet", 1, new Color(1f, 0.45f, 0.60f), PetIt);
            Action("Talk (3s)", 2, GameCatalog.Accent("mochi"), Talk);
            Action("Babble", 3, new Color(0.58f, 0.36f, 0.85f), Babble);
            Action("Sleep / Wake", 4, new Color(0.30f, 0.38f, 0.65f), ToggleSleep);
        }

        private void BuildScene()
        {
            var wall = Ui.Box(Root, "Wall", new Color(0.30f, 0.26f, 0.45f, 1f));
            Ui.Anchored(wall.Rt(), Vector2.zero, Vector2.one, new Vector2(0, 150), Vector2.zero);
            wall.raycastTarget = false;
            var floor = Ui.Box(Root, "Floor", new Color(0.50f, 0.34f, 0.26f, 1f));
            Ui.Anchored(floor.Rt(), Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 150));
            floor.raycastTarget = false;
            var skirt = Ui.Box(Root, "Skirting", new Color(0.82f, 0.74f, 0.68f, 1f));
            Ui.Anchored(skirt.Rt(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 146), new Vector2(0, 156));
            skirt.raycastTarget = false;

            // window with sun / moon
            var frame = Ui.Card(Root, "Window", new Color(0.92f, 0.88f, 0.80f), false);
            Ui.At(frame.Rt(), new Vector2(-330, 135), new Vector2(230, 190));
            var sky = Ui.Box(frame.transform, "Sky", new Color(0.55f, 0.80f, 0.98f));
            Ui.Stretch(sky.Rt(), 10);
            sky.raycastTarget = false;
            var mask = sky.gameObject.AddComponent<RectMask2D>();
            _sun = Ui.Dot(sky.transform, new Color(1f, 0.90f, 0.35f), 56).Rt();
            _moon = Ui.Dot(sky.transform, new Color(0.95f, 0.95f, 0.85f), 44).Rt();
            _sun.anchoredPosition = new Vector2(30, 20);
            _moon.anchoredPosition = new Vector2(0, -200);
            var barV = Ui.Box(frame.transform, "BarV", new Color(0.92f, 0.88f, 0.80f));
            Ui.At(barV.Rt(), Vector2.zero, new Vector2(8, 190));
            var barH = Ui.Box(frame.transform, "BarH", new Color(0.92f, 0.88f, 0.80f));
            Ui.At(barH.Rt(), Vector2.zero, new Vector2(230, 8));
            _skyImg = sky;

            // rug
            var rug = Ui.Dot(Root, new Color(0.78f, 0.33f, 0.36f, 0.95f), 400);
            Ui.At(rug.Rt(), new Vector2(0, -190), new Vector2(560, 120));
            rug.raycastTarget = false;
            var rug2 = Ui.Dot(rug.transform, new Color(0.92f, 0.62f, 0.45f, 0.95f), 300);
            rug2.Rt().sizeDelta = new Vector2(440, 84);
            rug2.raycastTarget = false;

            _night = Ui.Box(Root, "Night", new Color(0.02f, 0.03f, 0.15f, 0f));
            Ui.Stretch(_night.Rt());
            _night.raycastTarget = false;
        }

        private Image _skyImg;

        private void BuildFox()
        {
            _fox = Ui.NewRect(Root, "Fox");
            Ui.At(_fox, new Vector2(0, -20), new Vector2(400, 460));

            var tail = Ui.Dot(_fox, Orange, 150);
            _tailRt = tail.Rt();
            Ui.At(_tailRt, new Vector2(150, -120), new Vector2(190, 90));
            var tailTip = Ui.Dot(tail.transform, Color.white, 70);
            tailTip.Rt().anchoredPosition = new Vector2(60, 0);
            tail.raycastTarget = false;

            _body = Ui.Dot(_fox, Orange, 260);
            Ui.At(_body.Rt(), new Vector2(0, -110), new Vector2(240, 250));
            _body.raycastTarget = false;
            var belly = Ui.Dot(_body.transform, Cream, 150);
            belly.Rt().anchoredPosition = new Vector2(0, -20);
            belly.Rt().sizeDelta = new Vector2(140, 170);
            belly.raycastTarget = false;
            foreach (var sx in new[] { -1f, 1f })
            {
                var paw = Ui.Dot(_body.transform, Cream, 60);
                paw.Rt().anchoredPosition = new Vector2(sx * 52, -112);
                paw.Rt().sizeDelta = new Vector2(64, 40);
                paw.raycastTarget = false;
            }

            // head group (ears, face) moves/leans as a unit
            _headRt = Ui.NewRect(_fox, "HeadGroup");
            Ui.At(_headRt, new Vector2(0, 60), new Vector2(270, 220));

            _earL = Ear(-85, out _);
            _earR = Ear(85, out _);

            _head = Ui.Dot(_headRt, Orange, 250);
            Ui.Stretch(_head.Rt());
            _head.raycastTarget = true;
            var poke = _head.gameObject.AddComponent<Button>();
            poke.targetGraphic = _head;
            poke.transition = Selectable.Transition.None;
            poke.onClick.AddListener(Poke);

            _cheekL = Ui.Dot(_head.transform, Cream, 100);
            _cheekL.Rt().anchoredPosition = new Vector2(-70, -45);
            _cheekR = Ui.Dot(_head.transform, Cream, 100);
            _cheekR.Rt().anchoredPosition = new Vector2(70, -45);
            _cheekL.raycastTarget = _cheekR.raycastTarget = false;
            // blush
            foreach (var sx in new[] { -1f, 1f })
            {
                var blush = Ui.Dot(_head.transform, new Color(1f, 0.45f, 0.5f, 0.35f), 34);
                blush.Rt().anchoredPosition = new Vector2(sx * 92, -20);
                blush.raycastTarget = false;
            }

            _eyeL = Eye(-55, out _pupilL, out _lidL, out _eyeCloseL);
            _eyeR = Eye(55, out _pupilR, out _lidR, out _eyeCloseR);

            _browL = Brow(-55);
            _browR = Brow(55);

            var nose = Ui.Dot(_head.transform, Dark, 30);
            nose.Rt().anchoredPosition = new Vector2(0, -22);
            nose.Rt().sizeDelta = new Vector2(34, 24);
            nose.raycastTarget = false;

            _smile = Ui.Box(_head.transform, "Smile", Dark);
            _smile.sprite = Ui.Smile;
            _smile.raycastTarget = false;
            Ui.At(_smile.Rt(), new Vector2(0, -50), new Vector2(60, 26));

            _mouthOpen = Ui.Dot(_head.transform, new Color(0.55f, 0.12f, 0.15f), 50);
            _mouthOpen.Rt().anchoredPosition = new Vector2(0, -58);
            _mouthOpen.Rt().sizeDelta = new Vector2(40, 8);
            _mouthOpen.raycastTarget = false;
            _mouthOpen.gameObject.SetActive(false);

            // cookie (flies to the mouth when feeding)
            var cookie = Ui.Dot(_fox, new Color(0.80f, 0.55f, 0.28f), 40);
            _cookie = cookie.Rt();
            cookie.raycastTarget = false;
            foreach (var p in new[] { new Vector2(-6, 6), new Vector2(7, -3), new Vector2(0, -9) })
            {
                var chip = Ui.Dot(cookie.transform, new Color(0.35f, 0.2f, 0.1f), 6);
                chip.Rt().anchoredPosition = p;
                chip.raycastTarget = false;
            }
            cookie.gameObject.SetActive(false);
        }

        private RectTransform Ear(float x, out Image inner)
        {
            var ear = Ui.Box(_headRt, "Ear", Orange);
            Ui.At(ear.Rt(), new Vector2(x, 105), new Vector2(70, 70));
            ear.Rt().localRotation = Quaternion.Euler(0, 0, 45);
            ear.raycastTarget = false;
            inner = Ui.Box(ear.transform, "Inner", Dark);
            Ui.Stretch(inner.Rt(), 18);
            inner.raycastTarget = false;
            return ear.Rt();
        }

        private RectTransform Brow(float x)
        {
            var brow = Ui.Card(_head.transform, "Brow", Dark, false);
            Ui.At(brow.Rt(), new Vector2(x, 62), new Vector2(40, 7));
            brow.raycastTarget = false;
            return brow.Rt();
        }

        private Image Eye(float x, out RectTransform pupil, out Image lid, out Image closed)
        {
            var eye = Ui.Dot(_head.transform, Color.white, 56);
            eye.Rt().anchoredPosition = new Vector2(x, 15);
            eye.raycastTarget = false;
            var p = Ui.Dot(eye.transform, new Color(0.1f, 0.07f, 0.07f), 30);
            p.raycastTarget = false;
            pupil = p.Rt();
            var shine = Ui.Dot(p.transform, Color.white, 10);
            shine.Rt().anchoredPosition = new Vector2(5, 6);
            shine.raycastTarget = false;
            lid = Ui.Dot(eye.transform, Orange, 60);
            lid.Rt().anchoredPosition = Vector2.zero;
            lid.raycastTarget = false;
            lid.gameObject.SetActive(false);
            // happy-closed eye: an upside-down smile arc
            closed = Ui.Box(_head.transform, "EyeClosed", Dark);
            closed.sprite = Ui.Smile;
            closed.raycastTarget = false;
            Ui.At(closed.Rt(), new Vector2(x, 15), new Vector2(44, 20));
            closed.Rt().localScale = new Vector3(1, -1, 1);
            closed.gameObject.SetActive(false);
            return eye;
        }

        private Image Bar(string label, int row, Color color)
        {
            var pill = Ui.Pill(Root, "Stat", new Color(0f, 0f, 0f, 0.35f));
            Ui.Anchored(pill.Rt(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -150 - row * 44), new Vector2(270, -112 - row * 44));
            var l = Ui.Label(pill.transform, label, 17, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Anchored(l.Rt(), Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-150, 0));
            var bg = Ui.Pill(pill.transform, "BarBg", new Color(1, 1, 1, 0.15f));
            Ui.Anchored(bg.Rt(), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(80, -8), new Vector2(-14, 8));
            var fill = Ui.Pill(bg.transform, "Fill", color);
            fill.Rt().anchorMin = Vector2.zero;
            fill.Rt().anchorMax = Vector2.one;
            fill.Rt().offsetMin = fill.Rt().offsetMax = Vector2.zero;
            return fill;
        }

        private void Action(string text, int col, Color color, System.Action onClick)
        {
            var b = Ui.Btn(Root, text, color, onClick, 20);
            b.Rt().anchorMin = b.Rt().anchorMax = new Vector2(0.5f, 0f);
            Ui.Anchored(b.Rt(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
            b.Rt().anchoredPosition = new Vector2((col - 2) * 232, 52);
            b.Rt().sizeDelta = new Vector2(218, 56);
        }

        // ---- persistence & decay --------------------------------------------------------------

        private void Load()
        {
            _hunger = PlayerPrefs.GetFloat(KeyHunger, 80f);
            _happy = PlayerPrefs.GetFloat(KeyHappy, 80f);
            _energy = PlayerPrefs.GetFloat(KeyEnergy, 80f);
            var last = PlayerPrefs.GetString(KeyTime, "");
            if (long.TryParse(last, out var ticks))
            {
                var away = (float)System.TimeSpan.FromTicks(System.DateTime.UtcNow.Ticks - ticks).TotalMinutes;
                away = Mathf.Clamp(away, 0f, 600f);
                _hunger = Mathf.Max(10f, _hunger - away * 0.15f);
                _happy = Mathf.Max(10f, _happy - away * 0.10f);
                _energy = Mathf.Min(100f, _energy + away * 0.05f);
            }
        }

        private void Save()
        {
            PlayerPrefs.SetFloat(KeyHunger, _hunger);
            PlayerPrefs.SetFloat(KeyHappy, _happy);
            PlayerPrefs.SetFloat(KeyEnergy, _energy);
            PlayerPrefs.SetString(KeyTime, System.DateTime.UtcNow.Ticks.ToString());
            PlayerPrefs.Save();
        }

        // ---- interactions ----------------------------------------------------------------------

        private void Say(string s)
        {
            _say.text = s;
            _speechT = 0f;
        }

        private void Poke()
        {
            if (_sleeping) { Say("Zzz..."); _grumble = 0.5f; return; }
            _squeak = 0.5f;
            _happy = Mathf.Min(100f, _happy + 1f);
            Say("Eep!");
            PlayClip(MakeBabble(2, 0.10f, 900f, 1400f), 1f);
        }

        private void Feed()
        {
            if (_sleeping) { Say("Mochi is asleep."); return; }
            if (_hunger > 95f) { Say("Mochi is full!"); return; }
            _hunger = Mathf.Min(100f, _hunger + 25f);
            _happy = Mathf.Min(100f, _happy + 5f);
            _eat = 1.8f;
            Say("Nom nom nom!");
            PlayClip(MakeBabble(5, 0.07f, 400f, 600f), 1f);
        }

        private void PetIt()
        {
            if (_sleeping) { Say("Mochi is asleep."); return; }
            _happy = Mathf.Min(100f, _happy + 12f);
            _pet = 2.2f;
            Say("Purrrr~");
            PlayClip(MakeBabble(8, 0.05f, 250f, 330f), 1f);
        }

        private void ToggleSleep()
        {
            _sleeping = !_sleeping;
            _zIn = 0f;
            Say(_sleeping ? "Zzz... (tap Sleep / Wake to wake Mochi)" : "Good morning!");
            if (!_sleeping) _hopT = 0f;
        }

        private void Babble()
        {
            if (_sleeping) { Say("Mochi is asleep."); return; }
            Say("Blub blub!");
            _squeak = 0.6f;
            PlayClip(MakeBabble(10, 0.09f, 500f, 1100f), 1f);
        }

        private void Talk()
        {
            if (_sleeping) { Say("Mochi is asleep."); return; }
            if (_recording) return;
            if (Microphone.devices.Length == 0) { Say("No microphone found. Try Babble instead."); return; }
#if UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                Application.RequestUserAuthorization(UserAuthorization.Microphone);
                Say("Allow microphone access, then press Talk again.");
                return;
            }
#endif
            _recorded = Microphone.Start(null, false, RecordSeconds, RecordHz);
            _recording = true;
            _recordLeft = RecordSeconds;
            Say("Mochi is listening... speak now!");
        }

        private void FinishRecording()
        {
            _recording = false;
            Microphone.End(null);
            if (_recorded == null) return;
            Say("Mochi repeats:");
            PlayClip(_recorded, 1.55f); // higher pitch = squeaky fox voice
        }

        private void PlayClip(AudioClip clip, float pitch)
        {
            if (clip == null) return;
            var a = App.Audio;
            a.Stop();
            a.clip = clip;
            a.pitch = pitch;
            a.volume = 1f;
            a.Play();
            _talking = true;
            _talkLeft = clip.length / pitch;
        }

        private void StopAudio()
        {
            if (_recording) Microphone.End(null);
            if (App != null && App.Audio != null) App.Audio.Stop();
        }

        /// <summary>A string of sine "squeaks" with rising pitch; no audio assets needed.</summary>
        private static AudioClip MakeBabble(int notes, float noteLen, float lowHz, float highHz)
        {
            const int rate = 22050;
            var perNote = Mathf.RoundToInt(noteLen * rate);
            var data = new float[perNote * notes];
            for (var n = 0; n < notes; n++)
            {
                var hz = Mathf.Lerp(lowHz, highHz, Mathf.Abs(Mathf.Sin(n * 1.7f)));
                for (var i = 0; i < perNote; i++)
                {
                    var env = Mathf.Sin(Mathf.PI * i / perNote);
                    data[n * perNote + i] = Mathf.Sin(2f * Mathf.PI * hz * i / rate) * env * 0.4f;
                }
            }
            var clip = AudioClip.Create("babble", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---- animation --------------------------------------------------------------------------

        private static float Ease(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        public override void Update(float dt)
        {
            _t += dt;
            _speechT += dt;
            _fx.Update(dt);
            if (_squeak > 0f) _squeak -= dt;
            if (_grumble > 0f) _grumble -= dt;
            if (_recording)
            {
                _recordLeft -= dt;
                if (_recordLeft <= 0f || !Microphone.IsRecording(null)) FinishRecording();
            }
            if (_talking)
            {
                _talkLeft -= dt;
                if (_talkLeft <= 0f) _talking = false;
            }

            // slow decay while the screen is open
            _hunger = Mathf.Max(0f, _hunger - dt * 0.02f);
            _happy = Mathf.Max(0f, _happy - dt * 0.015f);
            _energy = _sleeping ? Mathf.Min(100f, _energy + dt * 2f) : Mathf.Max(0f, _energy - dt * 0.01f);
            _saveIn -= dt;
            if (_saveIn <= 0f) { _saveIn = 5f; Save(); }
            if (_sleeping && _energy >= 100f) { _sleeping = false; Say("Mochi woke up, fully rested!"); }

            _barHunger.Rt().anchorMax = new Vector2(Mathf.Max(0.04f, _hunger / 100f), 1);
            _barHappy.Rt().anchorMax = new Vector2(Mathf.Max(0.04f, _happy / 100f), 1);
            _barEnergy.Rt().anchorMax = new Vector2(Mathf.Max(0.04f, _energy / 100f), 1);

            var mood = Mathf.Clamp01((_hunger * 0.4f + _happy * 0.4f + _energy * 0.2f) / 100f); // 0 sad .. 1 joyful
            var hungry = _hunger < 30f;
            var tired = _energy < 25f && !_sleeping;
            _statusText.text = _sleeping ? "Sleeping" : hungry ? "Hungry" : tired ? "Sleepy" : mood > 0.75f ? "Joyful" : mood > 0.45f ? "Content" : "Grumpy";

            AnimateDayNight(dt);
            AnimateIdle(dt, mood, hungry, tired);
            AnimateActions(dt);
            AnimateFace(dt, mood, hungry, tired);
            AnimateSpeech();
        }

        private void AnimateDayNight(float dt)
        {
            _dayBlend = Mathf.MoveTowards(_dayBlend, _sleeping ? 1f : 0f, dt * 0.8f);
            var e = Ease(_dayBlend);
            _night.color = new Color(0.02f, 0.03f, 0.15f, 0.55f * e);
            _skyImg.color = Color.Lerp(new Color(0.55f, 0.80f, 0.98f), new Color(0.08f, 0.10f, 0.28f), e);
            _sun.anchoredPosition = new Vector2(30, Mathf.Lerp(20, -200, e));
            _moon.anchoredPosition = new Vector2(-20, Mathf.Lerp(-200, 25, e));
        }

        private void AnimateIdle(float dt, float mood, bool hungry, bool tired)
        {
            // breathing, bounce and random hops
            var breathe = Mathf.Sin(_t * (_sleeping ? 1.2f : 2.4f)) * (_sleeping ? 5f : 3f);
            var bounce = _squeak > 0f ? Mathf.Abs(Mathf.Sin(_squeak * 14f)) * 26f : 0f;
            if (!_sleeping && !_recording && _eat <= 0f && _pet <= 0f)
            {
                _nextHop -= dt * (mood > 0.6f ? 1.4f : 0.6f);
                if (_nextHop <= 0f && _hopT < 0f) { _hopT = 0f; _nextHop = Random.Range(7f, 14f); }
            }
            if (_hopT >= 0f)
            {
                _hopT += dt;
                bounce += Mathf.Sin(Mathf.Clamp01(_hopT / 0.55f) * Mathf.PI) * 42f;
                if (_hopT > 0.55f) _hopT = -1f;
            }
            var shakeX = _grumble > 0f ? Mathf.Sin(_t * 60f) * 5f : 0f;
            _fox.anchoredPosition = new Vector2(shakeX, -20 + breathe + bounce);
            var squash = 1f + Mathf.Sin(_t * 2.4f) * 0.012f;
            _body.Rt().localScale = new Vector3(2f - squash, squash, 1f);

            // hungry grumble
            if (hungry && !_sleeping && _grumble <= 0f && Random.value < dt * 0.08f)
            {
                _grumble = 0.6f;
                Say("My tummy is rumbling...");
            }

            // tail wags faster the happier Mochi is; droops when sad
            var wagSpeed = _sleeping ? 0.8f : Mathf.Lerp(1.5f, 9f, mood) * (_pet > 0f ? 1.6f : 1f);
            var wagAmp = _sleeping ? 4f : Mathf.Lerp(5f, 18f, mood);
            var baseAngle = Mathf.Lerp(5f, 38f, mood);
            _tailRt.localRotation = Quaternion.Euler(0, 0, baseAngle + Mathf.Sin(_t * wagSpeed) * wagAmp);

            // ears: random twitch, perk when listening/talking, droop when sad or sleepy
            _nextTwitch -= dt;
            if (_nextTwitch <= 0f) { _earTwitch = 0.25f; _nextTwitch = Random.Range(2.5f, 6f); }
            if (_earTwitch > 0f) _earTwitch -= dt;
            var twitch = _earTwitch > 0f ? Mathf.Sin(_earTwitch / 0.25f * Mathf.PI * 2f) * 14f : 0f;
            var perk = _recording || _talking ? -10f : 0f;
            var droop = (1f - mood) * 14f + (_sleeping || tired ? 12f : 0f);
            _earL.localRotation = Quaternion.Euler(0, 0, 45 + droop + perk + twitch);
            _earR.localRotation = Quaternion.Euler(0, 0, 45 - droop - perk);

            // head: gentle sway, leans into pets, nods while talking, droops when sleeping, yawn tilt
            var sway = Mathf.Sin(_t * 0.9f) * 1.5f;
            var lean = _pet > 0f ? Mathf.Sin(_t * 3f) * 5f + 7f : 0f;
            var nod = _talking ? Mathf.Sin(_t * 12f) * 2.5f : 0f;
            var sleepDrop = _sleeping ? -14f : tired ? -6f : 0f;
            var yawnTilt = _yawn > 0f ? Mathf.Sin(_yawn / 1.4f * Mathf.PI) * 6f : 0f;
            _headRt.localRotation = Quaternion.Euler(0, 0, sway + lean);
            _headRt.anchoredPosition = new Vector2(0, 60 + nod + sleepDrop + yawnTilt);
        }

        private void AnimateActions(float dt)
        {
            // eating: cookie flies to the mouth, chewing, crumbs
            if (_eat > 0f)
            {
                _eat -= dt;
                var p = 1f - _eat / 1.8f; // 0..1
                _cookie.gameObject.SetActive(p < 0.35f);
                var from = new Vector2(190, -60);
                var to = new Vector2(0, 10);
                _cookie.anchoredPosition = Vector2.Lerp(from, to, Ease(p / 0.35f)) + Vector2.up * Mathf.Sin(Mathf.Clamp01(p / 0.35f) * Mathf.PI) * 40f;
                _cookie.localScale = Vector3.one * (1f - Ease((p - 0.25f) / 0.1f) * 0.9f);
                if (p > 0.35f)
                {
                    _chew += dt * 14f;
                    if (Random.value < dt * 10f)
                        _fx.Emit(Ui.Circle, new Color(0.80f, 0.55f, 0.28f), FoxToRoot(new Vector2(Random.Range(-18f, 18f), 30f)),
                            new Vector2(Random.Range(-60f, 60f), Random.Range(10f, 70f)), Random.Range(5f, 9f), 0.7f, 420f, 0f, 0f);
                }
            }
            else _cookie.gameObject.SetActive(false);

            // petting: hearts rise from the head
            if (_pet > 0f)
            {
                _pet -= dt;
                _heartIn -= dt;
                if (_heartIn <= 0f)
                {
                    _heartIn = 0.22f;
                    _fx.Emit(Ui.Heart, new Color(1f, 0.38f, 0.55f), FoxToRoot(new Vector2(Random.Range(-70f, 70f), 130f)),
                        new Vector2(Random.Range(-25f, 25f), Random.Range(70f, 110f)), Random.Range(24f, 38f), 1.6f, 0f, Random.Range(-1f, 1f), 0.15f);
                }
            }

            // sleeping: floating Z letters
            if (_sleeping)
            {
                _zIn -= dt;
                if (_zIn <= 0f)
                {
                    _zIn = 1.3f;
                    _fx.EmitText("Z", Random.Range(30, 46), new Color(0.85f, 0.9f, 1f), FoxToRoot(new Vector2(70f, 140f)),
                        new Vector2(Random.Range(20f, 40f), 55f), 2.6f, 0f, 0.25f);
                }
            }

            // yawning when tired (and occasionally when bored)
            if (!_sleeping && _yawn <= 0f && _eat <= 0f)
            {
                _nextYawn -= dt * (_energy < 30f ? 4f : 1f);
                if (_nextYawn <= 0f) { _yawn = 1.4f; _nextYawn = Random.Range(25f, 45f); }
            }
            if (_yawn > 0f) _yawn -= dt;

            // sound rings while listening
            if (_recording)
            {
                _ringIn -= dt;
                if (_ringIn <= 0f)
                {
                    _ringIn = 0.35f;
                    var ring = _fx.Emit(Ui.Circle, new Color(1f, 1f, 1f, 0.35f), FoxToRoot(new Vector2(0, 60f)), Vector2.zero, 160f, 1.1f, 0f, 0f, 260f);
                }
            }
        }

        private Vector2 FoxToRoot(Vector2 local)
        {
            // particle layer is stretched over Root, whose centre is the origin of Fox's parent space
            return _fox.anchoredPosition + local;
        }

        private void AnimateFace(float dt, float mood, bool hungry, bool tired)
        {
            // blinking
            _blinkIn -= dt;
            var blink = _blinkIn < 0f && _blinkIn > -0.12f;
            if (_blinkIn < -0.12f) _blinkIn = Random.Range(2f, 5f);
            var happyClosed = _pet > 0f;
            var closed = _sleeping || (_yawn > 0.2f && _yawn < 1.2f);
            _lidL.gameObject.SetActive(blink || closed || tired && Mathf.Sin(_t * 0.6f) > 0.6f);
            _lidR.gameObject.SetActive(_lidL.gameObject.activeSelf);
            _eyeCloseL.gameObject.SetActive(happyClosed);
            _eyeCloseR.gameObject.SetActive(happyClosed);
            if (happyClosed)
            {
                _lidL.gameObject.SetActive(false);
                _lidR.gameObject.SetActive(false);
                _eyeL.color = _eyeR.color = Orange;
                _pupilL.gameObject.SetActive(false);
                _pupilR.gameObject.SetActive(false);
            }
            else
            {
                _eyeL.color = _eyeR.color = Color.white;
                _pupilL.gameObject.SetActive(true);
                _pupilR.gameObject.SetActive(true);
            }

            // eyes wander to a new spot every so often; look toward the cookie while eating
            _nextLook -= dt;
            if (_nextLook <= 0f)
            {
                _nextLook = Random.Range(0.8f, 2.6f);
                _lookTx = Random.Range(-9f, 9f);
                _lookTy = Random.Range(-4f, 5f);
            }
            if (_eat > 1.2f) { _lookTx = 8f; _lookTy = -3f; }
            _lookX = Mathf.Lerp(_lookX, _lookTx, dt * 8f);
            _lookY = Mathf.Lerp(_lookY, _lookTy, dt * 8f);
            _pupilL.anchoredPosition = _pupilR.anchoredPosition = new Vector2(_lookX, _lookY);
            var wide = _squeak > 0f ? 1.2f : 1f;
            _eyeL.Rt().localScale = _eyeR.Rt().localScale = new Vector3(wide, wide, 1f);

            // eyebrows: raised when startled/listening, angled down when grumpy, tilted up in the middle when sad
            var raise = _squeak > 0f || _recording ? 9f : 0f;
            var angle = mood < 0.35f ? Mathf.Lerp(-18f, 0f, mood / 0.35f) : 0f;
            if (hungry) angle -= 8f;
            _browL.anchoredPosition = new Vector2(-55, 62 + raise + (_sleeping ? -6f : 0f));
            _browR.anchoredPosition = new Vector2(55, 62 + raise + (_sleeping ? -6f : 0f));
            _browL.localRotation = Quaternion.Euler(0, 0, -angle);
            _browR.localRotation = Quaternion.Euler(0, 0, angle);

            // mouth: smile curve follows mood, opens for talking / yawning / chewing
            var open = 0f;
            if (_talking && App.Audio.isPlaying)
            {
                App.Audio.GetOutputData(_samples, 0);
                var sum = 0f;
                for (var i = 0; i < _samples.Length; i++) sum += _samples[i] * _samples[i];
                open = Mathf.Clamp01(Mathf.Sqrt(sum / _samples.Length) * 7f);
            }
            else if (_recording) open = 0.25f;
            else if (_yawn > 0f) open = Mathf.Sin(Mathf.Clamp01(_yawn / 1.4f) * Mathf.PI);
            else if (_eat > 0f && _eat < 1.2f) open = Mathf.Abs(Mathf.Sin(_chew)) * 0.35f;
            else if (_squeak > 0f) open = 0.4f;
            var showOpen = open > 0.04f;
            _mouthOpen.gameObject.SetActive(showOpen);
            _smile.gameObject.SetActive(!showOpen && !_sleeping);
            if (showOpen) _mouthOpen.Rt().sizeDelta = new Vector2(40f, 8f + open * 44f);
            var curve = Mathf.Lerp(-1f, 1f, Mathf.Clamp01((mood - 0.25f) / 0.5f)); // frown..smile
            if (_pet > 0f) curve = 1.4f;
            _smile.Rt().localScale = new Vector3(1f, curve, 1f);
            _smile.Rt().anchoredPosition = new Vector2(0, curve >= 0f ? -50f : -62f);
        }

        private void AnimateSpeech()
        {
            // pop in whenever Mochi says something, fade when idle for a while
            var pop = Ease(_speechT / 0.18f);
            var fade = 1f - Ease((_speechT - 7f) / 1.5f);
            _speech.localScale = Vector3.one * (0.85f + 0.15f * pop);
            var g = _speech.GetComponent<CanvasGroup>();
            if (g == null) g = _speech.gameObject.AddComponent<CanvasGroup>();
            g.alpha = pop * fade;
        }

        public override void Destroy()
        {
            Save();
            StopAudio();
        }
    }
}
