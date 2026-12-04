using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem.UI;
#endif

namespace AventuraKids
{
    /// <summary>
    /// "Atrapa la palabra" - Aventura Kids (Unity). Se crea sola al dar Play.
    /// Requiere el paquete Unity UI (com.unity.ugui). Toda la interfaz, sprites,
    /// animaciones y sonidos se generan por codigo; solo usa los PNG y la fuente de Resources.
    /// </summary>
    public class AtrapaLaPalabra : MonoBehaviour
    {
        // ---- Reglas ----
        const float Seconds = 30f;
        const int Goal = 8;
        const int TotalGoal = Goal * 2;
        const int StartingLives = 3;
        const int WinPoints = 50;
        const float SpawnEvery = 0.95f;
        const float FallSeconds = 4.2f;
        const float ItemSize = 220f;

        static readonly string[,] Words =
        {
            {"PERRO","perro"},{"GATO","gato"},{"PEZ","pez"},{"ELEFANTE","elefante"},{"LEÓN","leon"},{"RANA","rana"},{"TORTUGA","tortuga"},
            {"MANZANA","manzana"},{"PLÁTANO","platano"},{"UVAS","uvas"},{"SANDÍA","sandia"},{"FRESA","fresa"},{"NARANJA","naranja"},{"PIÑA","pina"},
            {"CASA","casa"},{"CAMA","cama"},{"SILLA","silla"},{"PELOTA","pelota"},{"LIBROS","libros"},{"PUERTA","puerta"},{"RELOJ","reloj"},
        };

        // ---- Paleta ----
        static readonly Color Purple = Hex("8A4FE0"), DeepPurple = Hex("4B2A9B"), Pink = Hex("FF5D8F"), Yellow = Hex("FFC93C");
        static readonly Color Green = Hex("5FD13E"), GreenDark = Hex("3C9E26"), Blue = Hex("3FA3FF"), BlueDark = Hex("2677C9");
        static readonly Color Orange = Hex("FF9F2E"), Red = Hex("FF5252"), Ink = Hex("3A2370"), Grey = new Color(0.75f, 0.72f, 0.85f);
        static readonly Color[] Rings = { Hex("FF5D8F"), Hex("FFC93C"), Hex("5FD13E"), Hex("3FA3FF"), Hex("8A4FE0"), Hex("FF9F2E") };

        enum Phase { Intro, Play, End }

        class Item { public GameObject go; public RectTransform rt; public Image inner; public int word; public bool coin; public float x, y, wrongUntil, wob; }
        class Anim { public float t, dur; public System.Action<float> step; public System.Action done; }
        class Bob { public RectTransform rt; public Vector2 basePos; public float phase, amp; }

        Phase phase;
        Font font;
        RectTransform root, safe, field, timerFill, cloudLayer;
        GameObject introPanel, playPanel, endPanel;
        CanvasGroup introCg, playCg, endCg;
        Text introPoints, introBest, timeText, targetWord, endTitle, endBody, hudLives, hudCoins, hudLevel;
        Image[] goalStars, endStars;
        Image timerFillImg;
        RectTransform targetCard, playBtn;
        RawImage[] endDecor;
        AudioSource audioSrc;
        AudioClip sndOk, sndNo, sndWin, sndLose, sndTick;
        Sprite round, circle, star;
        Texture2D gradient;
        readonly Dictionary<string, Texture2D> tex = new Dictionary<string, Texture2D>();
        readonly List<Item> items = new List<Item>();
        readonly List<Anim> anims = new List<Anim>();
        readonly List<Bob> bobs = new List<Bob>();
        readonly List<RectTransform> clouds = new List<RectTransform>();
        readonly List<float> cloudSpeed = new List<float>();
        readonly List<float> cloudX = new List<float>();
        int shownSec = -1;

        int target, score, lastTick, lives, coins, level;
        float timeLeft, spawnTimer, lastTargetSpawn;
        bool won;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (GameObject.Find("AtrapaLaPalabra") != null) return;
            new GameObject("AtrapaLaPalabra").AddComponent<AtrapaLaPalabra>();
        }

        void Awake()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Application.targetFrameRate = 60;
            font = Resources.Load<Font>("Fonts/LilitaOne-Regular");
            if (font == null)
            {
#if UNITY_2022_2_OR_NEWER
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
            }
            round = MakeRounded(128, 56, true);
            circle = MakeRounded(128, 64, false);
            star = MakeStar(128);
            gradient = MakeGradient(Hex("64C2FF"), Hex("E9D8FF"));
            audioSrc = gameObject.AddComponent<AudioSource>();
            BuildSounds();
            EnsureEventSystem();
            BuildUI();
            Show(Phase.Intro);
        }

        // =====================================================================
        //  Flujo
        // =====================================================================
        void StartGame()
        {
            ClearItems();
            score = 0; lives = StartingLives; coins = 0; level = 1; won = false; lastTick = 99; shownSec = -1;
            timeLeft = Seconds; spawnTimer = 0f; lastTargetSpawn = -10f;
            foreach (var s in goalStars) s.color = Grey;
            UpdateHud();
            NewTarget(-1);
            Show(Phase.Play);
            Canvas.ForceUpdateCanvases();
        }

        void NewTarget(int previous)
        {
            int n = Words.GetLength(0), t;
            do { t = Random.Range(0, n); } while (t == previous);
            target = t;
            targetWord.text = Words[target, 0];
            Pop(targetCard, 0.35f, 0.85f);
        }

        void EndGame()
        {
            won = score >= TotalGoal;
            ClearItems();
            int points = PlayerPrefs.GetInt("ak_points", 0), best = PlayerPrefs.GetInt("ak_best", 0);
            if (won) points += WinPoints;
            if (score > best) best = score;
            PlayerPrefs.SetInt("ak_points", points);
            PlayerPrefs.SetInt("ak_best", best);
            PlayerPrefs.SetInt("ak_games", PlayerPrefs.GetInt("ak_games", 0) + 1);
            if (won) PlayerPrefs.SetInt("ak_wins", PlayerPrefs.GetInt("ak_wins", 0) + 1);
            PlayerPrefs.Save();

            int stars = score >= TotalGoal ? 3 : score >= TotalGoal / 2 ? 2 : score >= TotalGoal / 4 ? 1 : 0;
            endTitle.text = won ? "¡Lo lograste!" : "¡Casi lo logras!";
            endBody.text = "Atrapaste <color=#FF5D8F>" + score + "</color> " + (score == 1 ? "palabra" : "palabras") +
                           (won ? "\n¡Ganaste <color=#5FD13E>+" + WinPoints + "</color> puntos!" : "\nNecesitas completar los 2 niveles (" + TotalGoal + " palabras) para ganar") +
                           "\nMonedas: <color=#FF9F2E>" + coins + "</color>" +
                           "\nPuntos totales: <color=#8A4FE0>" + points + "</color>";
            Show(Phase.End);
            for (int i = 0; i < endStars.Length; i++)
            {
                var im = endStars[i]; bool on = i < stars; im.color = Grey; im.rectTransform.localScale = Vector3.zero;
                float delay = 0.35f + i * 0.3f;
                Tween(delay, p => { }, () =>
                {
                    if (im == null) return;
                    im.color = on ? Yellow : Grey; Pop(im.rectTransform, 0.45f, 0.4f);
                    if (on) Play(sndOk);
                });
            }
            Play(won ? sndWin : sndLose);
            if (won) Confetti();
        }

        void Update()
        {
            AmbientUpdate();
            TickAnims(Time.unscaledDeltaTime);
            if (phase != Phase.Play) return;

            float dt = Time.deltaTime;
            timeLeft -= dt;
            if (timeLeft <= 0f) { EndGame(); return; }

            float frac = timeLeft / Seconds;
            timerFill.anchorMax = new Vector2(Mathf.Max(0.05f, frac), 1f);
            timerFill.offsetMin = new Vector2(6, 6); timerFill.offsetMax = new Vector2(-6, -6);
            timerFillImg.color = frac > 0.5f ? Green : frac > 0.25f ? Orange : Red;
            int sec = Mathf.CeilToInt(timeLeft);
            if (sec != shownSec) { shownSec = sec; timeText.text = sec.ToString(); }
            if (sec <= 3 && sec != lastTick) { lastTick = sec; Play(sndTick); }

            spawnTimer -= dt;
            if (spawnTimer <= 0f) { Spawn(); spawnTimer = level == 1 ? SpawnEvery : SpawnEvery * 0.72f; }

            float h = field.rect.height, speed = h / FallSeconds;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var it = items[i];
                it.y += speed * dt;
                if (it.y > h + ItemSize) { Destroy(it.go); items.RemoveAt(i); continue; }
                float shake = Time.time < it.wrongUntil ? Mathf.Sin(Time.time * 60f) * 14f : 0f;
                it.rt.anchoredPosition = new Vector2(it.x + shake, -it.y + ItemSize * 0.5f);
                it.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 3f + it.wob) * 9f);
                it.inner.color = Time.time < it.wrongUntil ? new Color(1f, 0.8f, 0.8f) : Color.white;
            }
        }

        void Spawn()
        {
            bool isCoin = Random.value < 0.16f;
            bool hasTarget = items.Exists(i => !i.coin && i.word == target);
            int word = isCoin ? -1 : (!hasTarget && Time.time - lastTargetSpawn > 1.2f) ? target : Random.Range(0, Words.GetLength(0));
            if (!isCoin && word == target) lastTargetSpawn = Time.time;

            float w = field.rect.width, half = ItemSize * 0.5f;
            var it = new Item { word = word, coin = isCoin, x = Random.Range(half, Mathf.Max(half + 1f, w - half)), y = -ItemSize, wob = Random.value * 6f };
            var rt = NewRect("Item", field, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(ItemSize, ItemSize);
            it.go = rt.gameObject; it.rt = rt;

            var ring = it.go.AddComponent<Image>(); ring.sprite = circle; ring.color = it.coin ? Yellow : Rings[Random.Range(0, Rings.Length)];
            AddShadow(ring.gameObject, new Color(0, 0, 0, 0.25f), new Vector2(0, -9));
            var btn = it.go.AddComponent<UnityEngine.UI.Button>(); btn.targetGraphic = ring; btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => OnItemTapped(it));

            var inRt = NewRect("Fondo", rt, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f), Vector2.zero, Vector2.zero);
            it.inner = inRt.gameObject.AddComponent<Image>(); it.inner.sprite = circle; it.inner.raycastTarget = false;
            var imgRt = NewRect("Dibujo", rt, new Vector2(0.19f, 0.19f), new Vector2(0.81f, 0.81f), Vector2.zero, Vector2.zero);
            if (it.coin)
            {
                var coinIcon = imgRt.gameObject.AddComponent<Image>(); coinIcon.sprite = star; coinIcon.color = Orange; coinIcon.raycastTarget = false;
            }
            else
            {
                var raw = imgRt.gameObject.AddComponent<RawImage>(); raw.texture = Tex(Words[word, 1]); raw.raycastTarget = false;
            }
            items.Add(it);
        }

        void OnItemTapped(Item it)
        {
            if (phase != Phase.Play || !items.Contains(it)) return;
            if (it.coin)
            {
                coins++; Play(sndOk); Vector2 coinPos = it.rt.anchoredPosition;
                RemoveItemWithEffect(it, coinPos, "+1 MONEDA"); UpdateHud(); return;
            }
            if (it.word == target)
            {
                score++; Play(sndOk);
                if (score <= goalStars.Length) { var g = goalStars[score - 1]; g.color = Yellow; Pop(g.rectTransform, 0.4f, 0.5f); }
                Vector2 pos = it.rt.anchoredPosition;
                RemoveItemWithEffect(it, pos, "+1");
                if (score == Goal && level == 1)
                {
                    level = 2; timeLeft = Seconds; spawnTimer = 0f; lastTargetSpawn = -10f;
                    foreach (var item in items) if (item.go) Destroy(item.go);
                    items.Clear(); UpdateHud(); NewTarget(target);
                    Floating("¡NIVEL 2!", new Vector2(field.rect.width * 0.5f, -field.rect.height * 0.35f));
                }
                else { UpdateHud(); NewTarget(target); }
                if (score >= TotalGoal) EndGame();
            }
            else
            {
                Play(sndNo); it.wrongUntil = Time.time + 0.4f; lives--; UpdateHud();
                if (lives <= 0) EndGame();
            }
        }

        void RemoveItemWithEffect(Item it, Vector2 pos, string message)
        {
            items.Remove(it);
            var cg = it.go.AddComponent<CanvasGroup>(); var rt = it.rt; var go = it.go;
            Tween(0.22f, p => { if (go == null) return; rt.localScale = Vector3.one * (1f + 0.5f * p); cg.alpha = 1f - p; }, () => { if (go != null) Destroy(go); });
            Burst(pos); Floating(message, pos);
        }

        void UpdateHud()
        {
            if (hudLives) hudLives.text = "VIDAS: " + new string('♥', Mathf.Max(0, lives)) + new string('♡', Mathf.Max(0, StartingLives - lives));
            if (hudCoins) hudCoins.text = "MONEDAS: " + coins;
            if (hudLevel) hudLevel.text = "NIVEL " + level + " / 2";
        }

        void ClearItems() { foreach (var it in items) if (it.go) Destroy(it.go); items.Clear(); }

        void Show(Phase p)
        {
            phase = p;
            introPanel.SetActive(p == Phase.Intro); playPanel.SetActive(p == Phase.Play); endPanel.SetActive(p == Phase.End);
            var cg = p == Phase.Intro ? introCg : p == Phase.Play ? playCg : endCg;
            var rt = (RectTransform)cg.transform;
            cg.alpha = 0f; rt.localScale = Vector3.one * 0.94f;
            Tween(0.3f, t => { cg.alpha = t; rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, EaseBack(t)); });
            if (p == Phase.Intro) { introPoints.text = PlayerPrefs.GetInt("ak_points", 0).ToString(); introBest.text = PlayerPrefs.GetInt("ak_best", 0).ToString(); }
            if (p == Phase.End) for (int i = 0; i < endDecor.Length; i++) endDecor[i].texture = Tex(Words[Random.Range(0, Words.GetLength(0)), 1]);
        }

        // =====================================================================
        //  Efectos y animaciones
        // =====================================================================
        Anim Tween(float dur, System.Action<float> step, System.Action done = null)
        {
            var a = new Anim { dur = Mathf.Max(0.01f, dur), step = step, done = done }; anims.Add(a); return a;
        }

        void TickAnims(float dt)
        {
            for (int i = anims.Count - 1; i >= 0; i--)
            {
                if (i >= anims.Count) continue;
                var a = anims[i]; a.t += dt;
                float p = Mathf.Clamp01(a.t / a.dur);
                a.step?.Invoke(p);
                if (p >= 1f) { anims.Remove(a); a.done?.Invoke(); }
            }
        }

        static float EaseBack(float t) { const float c = 1.70158f; t -= 1f; return 1f + (c + 1f) * t * t * t + c * t * t; }

        void Pop(RectTransform rt, float dur, float from)
        {
            if (rt == null) return;
            Tween(dur, p => { if (rt != null) rt.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, EaseBack(p)); });
        }

        void AmbientUpdate()
        {
            float rw = root.rect.width;
            for (int i = 0; i < clouds.Count; i++)
            {
                cloudX[i] += cloudSpeed[i] * Time.unscaledDeltaTime;
                if (cloudX[i] > 1.25f) cloudX[i] = -0.25f;
                clouds[i].anchoredPosition = new Vector2(cloudX[i] * rw, 0f);
            }
            foreach (var b in bobs) if (b.rt) b.rt.anchoredPosition = b.basePos + new Vector2(0, Mathf.Sin(Time.unscaledTime * 2f + b.phase) * b.amp);
            if (playBtn && phase == Phase.Intro) playBtn.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.035f);
        }

        void Burst(Vector2 pos)
        {
            for (int i = 0; i < 9; i++)
            {
                var rt = NewRect("Chispa", field, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
                rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = Vector2.one * Random.Range(34f, 62f); rt.anchoredPosition = pos;
                var im = rt.gameObject.AddComponent<Image>(); im.sprite = i % 2 == 0 ? star : circle; im.raycastTarget = false;
                Color c = i % 2 == 0 ? Yellow : Rings[Random.Range(0, Rings.Length)]; im.color = c;
                float ang = (i / 9f) * Mathf.PI * 2f + Random.value * 0.5f, dist = Random.Range(130f, 230f);
                Vector2 end = pos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist, start = pos;
                var go = rt.gameObject;
                Tween(0.5f, p => { if (go == null) return; float e = 1f - (1f - p) * (1f - p); rt.anchoredPosition = Vector2.Lerp(start, end, e); rt.localScale = Vector3.one * (1f - p * 0.6f); im.color = new Color(c.r, c.g, c.b, 1f - p); },
                      () => { if (go != null) Destroy(go); });
            }
        }

        void Floating(string text, Vector2 pos)
        {
            var rt = NewRect("Mas", field, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(300, 120); rt.anchoredPosition = pos;
            var t = rt.gameObject.AddComponent<Text>(); StyleText(t, text, 96, Color.white); AddOutline(t.gameObject, Pink, 5f);
            var go = rt.gameObject; Vector2 start = pos;
            Tween(0.8f, p => { if (go == null) return; rt.anchoredPosition = start + new Vector2(0, 170f * p); rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1f, EaseBack(Mathf.Min(1f, p * 3f))); t.color = new Color(1, 1, 1, 1f - Mathf.Clamp01((p - 0.5f) * 2f)); },
                  () => { if (go != null) Destroy(go); });
        }

        void Confetti()
        {
            float w = safe.rect.width, h = safe.rect.height;
            for (int i = 0; i < 70; i++)
            {
                var rt = NewRect("Confeti", endPanel.transform, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
                rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(Random.Range(18f, 32f), Random.Range(30f, 52f));
                var im = rt.gameObject.AddComponent<Image>(); im.raycastTarget = false; im.color = Rings[Random.Range(0, Rings.Length)];
                float x0 = Random.Range(0f, w), sway = Random.Range(40f, 120f), spin = Random.Range(-540f, 540f), dur = Random.Range(2f, 3.4f), ph = Random.value * 6f, delay = Random.value * 0.6f;
                var go = rt.gameObject; float timer = 0f;
                Tween(dur + delay, p =>
                {
                    if (go == null) return;
                    timer = Mathf.Max(0f, p * (dur + delay) - delay) / dur;
                    rt.anchoredPosition = new Vector2(x0 + Mathf.Sin(timer * 6f + ph) * sway, 80f - timer * (h + 160f));
                    rt.localRotation = Quaternion.Euler(0, 0, spin * timer);
                }, () => { if (go != null) Destroy(go); });
            }
        }

        // =====================================================================
        //  Interfaz
        // =====================================================================
        void BuildUI()
        {
            var cgo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            cgo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = cgo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1080, 1920); sc.matchWidthOrHeight = 0.5f;
            root = (RectTransform)cgo.transform;

            var bg = NewRect("Fondo", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var raw = bg.gameObject.AddComponent<RawImage>(); raw.texture = gradient; raw.raycastTarget = false;
            cloudLayer = NewRect("Nubes", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 6; i++) MakeCloud(i);

            safe = NewRect("ZonaSegura", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var sa = Screen.safeArea;
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);

            BuildIntro(); BuildPlay(); BuildEnd();
        }

        void MakeCloud(int i)
        {
            float y = 0.12f + (i * 0.17f) % 0.8f, size = Random.Range(220f, 360f);
            var rt = NewRect("Nube", cloudLayer, new Vector2(0, y), new Vector2(0, y), Vector2.zero, Vector2.zero);
            rt.sizeDelta = new Vector2(size, size * 0.5f);
            float[] xs = { 0.25f, 0.5f, 0.75f, 0.5f }, ys = { 0.35f, 0.55f, 0.35f, 0.3f }, ds = { 0.5f, 0.7f, 0.5f, 0.8f };
            for (int k = 0; k < 4; k++)
            {
                var c = NewRect("c", rt, new Vector2(xs[k], ys[k]), new Vector2(xs[k], ys[k]), Vector2.zero, Vector2.zero);
                c.sizeDelta = Vector2.one * size * ds[k] * 0.7f;
                var im = c.gameObject.AddComponent<Image>(); im.sprite = circle; im.color = new Color(1, 1, 1, 0.55f); im.raycastTarget = false;
            }
            clouds.Add(rt); cloudSpeed.Add(Random.Range(0.006f, 0.02f)); cloudX.Add(Random.Range(-0.2f, 1.1f));
        }

        void BuildIntro()
        {
            introPanel = Panel("Intro", out introCg);
            var p = introPanel.transform;

            var title = Label(p, "Atrapa la\n<color=#FFD23F>PALABRA</color>", 138, Color.white, new Vector2(0.03f, 0.70f), new Vector2(0.97f, 0.95f));
            title.lineSpacing = 0.85f; AddOutline(title.gameObject, DeepPurple, 9f); AddShadow(title.gameObject, new Color(0, 0, 0, 0.3f), new Vector2(0, -10));

            // Heroe: tres bolitas con dibujos que flotan
            Hero(p, "perro", new Vector2(0.22f, 0.50f), 270f, 0f);
            Hero(p, "casa", new Vector2(0.78f, 0.50f), 270f, 1.6f);
            Hero(p, "manzana", new Vector2(0.50f, 0.575f), 400f, 0.8f);

            var card = Card(p, new Vector2(0.06f, 0.20f), new Vector2(0.94f, 0.405f));
            string[] steps = { "Lee la palabra de arriba", "Toca el dibujo que cae", "Completa 2 niveles y recoge monedas" };
            Color[] cols = { Purple, Pink, Green };
            for (int i = 0; i < 3; i++)
            {
                float y1 = 0.96f - i * 0.32f, y0 = y1 - 0.28f;
                float ym = (y0 + y1) * 0.5f;
                var n = NewRect("Num", card, new Vector2(0.05f, ym), new Vector2(0.05f, ym), Vector2.zero, Vector2.zero);
                n.pivot = new Vector2(0, 0.5f); n.sizeDelta = new Vector2(96, 96); n.anchoredPosition = Vector2.zero;
                var ni = n.gameObject.AddComponent<Image>(); ni.sprite = circle; ni.color = cols[i];
                Label(n, (i + 1).ToString(), 64, Color.white, Vector2.zero, Vector2.one);
                var tx = Label(card, steps[i], 46, Ink, new Vector2(0.24f, y0), new Vector2(0.97f, y1)); tx.alignment = TextAnchor.MiddleLeft;
            }

            Chip(p, new Vector2(0.06f, 0.115f), new Vector2(0.48f, 0.185f), true, out introPoints);
            Chip(p, new Vector2(0.52f, 0.115f), new Vector2(0.94f, 0.185f), false, out introBest);
            playBtn = MakeButton(p, "¡JUGAR!", Green, GreenDark, new Vector2(0.12f, 0.02f), new Vector2(0.88f, 0.105f), 86, StartGame);
        }

        void BuildPlay()
        {
            playPanel = Panel("Juego", out playCg);
            var p = playPanel.transform;

            var bar = NewRect("Barra", p, new Vector2(0.04f, 0.925f), new Vector2(0.96f, 0.985f), Vector2.zero, Vector2.zero);
            var track = bar.gameObject.AddComponent<Image>(); track.sprite = round; track.type = Image.Type.Sliced; track.color = new Color(0.29f, 0.16f, 0.6f, 0.55f);
            timerFill = NewRect("Relleno", bar, new Vector2(0, 0), new Vector2(1, 1), new Vector2(6, 6), new Vector2(-6, -6));
            timerFill.offsetMin = new Vector2(6, 6); timerFill.offsetMax = new Vector2(-6, -6);
            timerFillImg = timerFill.gameObject.AddComponent<Image>(); timerFillImg.sprite = round; timerFillImg.type = Image.Type.Sliced; timerFillImg.color = Green;
            timeText = Label(bar, "30", 54, Color.white, Vector2.zero, Vector2.one); AddOutline(timeText.gameObject, DeepPurple, 4f);

            goalStars = new Image[TotalGoal];
            for (int i = 0; i < TotalGoal; i++)
            {
                float cx = (i + 0.5f) / TotalGoal;
                var s = NewRect("Estrella", p, new Vector2(0.04f + cx * 0.92f, 0.895f), new Vector2(0.04f + cx * 0.92f, 0.895f), Vector2.zero, Vector2.zero);
                s.sizeDelta = Vector2.one * 48f;
                goalStars[i] = s.gameObject.AddComponent<Image>(); goalStars[i].sprite = star; goalStars[i].color = Grey; goalStars[i].raycastTarget = false;
                AddShadow(s.gameObject, new Color(0, 0, 0, 0.2f), new Vector2(0, -5));
            }

            hudLives = Label(p, "VIDAS: ♥♥♥", 34, Red, new Vector2(0.04f, 0.855f), new Vector2(0.42f, 0.91f));
            hudCoins = Label(p, "MONEDAS: 0", 34, Orange, new Vector2(0.48f, 0.855f), new Vector2(0.96f, 0.91f));
            hudLevel = Label(p, "NIVEL 1 / 2", 30, Purple, new Vector2(0.30f, 0.805f), new Vector2(0.70f, 0.85f));
            var tc = Card(p, new Vector2(0.06f, 0.70f), new Vector2(0.94f, 0.80f));
            targetCard = (RectTransform)tc;
            Label(tc, "ATRAPA", 38, Purple, new Vector2(0, 0.66f), new Vector2(1, 0.97f));
            targetWord = Label(tc, "", 104, Pink, new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.72f));
            targetWord.resizeTextForBestFit = true; targetWord.resizeTextMinSize = 50; targetWord.resizeTextMaxSize = 104;

            field = NewRect("Campo", p, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.685f), Vector2.zero, Vector2.zero);
            var fi = field.gameObject.AddComponent<Image>(); fi.sprite = round; fi.type = Image.Type.Sliced; fi.color = new Color(1, 1, 1, 0.35f);
            field.gameObject.AddComponent<RectMask2D>();
        }

        void BuildEnd()
        {
            endPanel = Panel("Final", out endCg);
            var card = Card(endPanel.transform, new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.90f));
            endDecor = new RawImage[3];
            for (int i = 0; i < 3; i++)
            {
                var an = new Vector2(0.28f + i * 0.22f, i == 1 ? 0.905f : 0.895f);
                var rt = NewRect("Dibujo", card, an, an, Vector2.zero, Vector2.zero);
                rt.sizeDelta = Vector2.one * 170f;
                endDecor[i] = rt.gameObject.AddComponent<RawImage>(); endDecor[i].raycastTarget = false;
                bobs.Add(new Bob { rt = rt, basePos = Vector2.zero, phase = i * 1.2f, amp = 10f });
            }
            endTitle = Label(card, "", 100, Purple, new Vector2(0.03f, 0.70f), new Vector2(0.97f, 0.84f));
            endTitle.resizeTextForBestFit = true; endTitle.resizeTextMinSize = 50; endTitle.resizeTextMaxSize = 100;

            endStars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                float cx = 0.25f + i * 0.25f, cy = i == 1 ? 0.615f : 0.595f, sz = i == 1 ? 210f : 160f;
                var s = NewRect("Estrella", card, new Vector2(cx, cy), new Vector2(cx, cy), Vector2.zero, Vector2.zero);
                s.sizeDelta = Vector2.one * sz;
                endStars[i] = s.gameObject.AddComponent<Image>(); endStars[i].sprite = star; endStars[i].color = Grey; endStars[i].raycastTarget = false;
                AddShadow(s.gameObject, new Color(0, 0, 0, 0.22f), new Vector2(0, -8));
            }
            endBody = Label(card, "", 54, Ink, new Vector2(0.05f, 0.32f), new Vector2(0.95f, 0.50f));
            endBody.lineSpacing = 1.05f;
            MakeButton(card, "JUGAR OTRA VEZ", Green, GreenDark, new Vector2(0.08f, 0.17f), new Vector2(0.92f, 0.29f), 62, StartGame);
            MakeButton(card, "INICIO", Blue, BlueDark, new Vector2(0.08f, 0.03f), new Vector2(0.92f, 0.145f), 56, () => Show(Phase.Intro));
        }

        // ---- piezas ----
        GameObject Panel(string name, out CanvasGroup cg)
        {
            var rt = NewRect(name, safe, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            cg = rt.gameObject.AddComponent<CanvasGroup>(); return rt.gameObject;
        }

        RectTransform NewRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax; return rt;
        }

        Transform Card(Transform parent, Vector2 aMin, Vector2 aMax)
        {
            var rt = NewRect("Tarjeta", parent, aMin, aMax, Vector2.zero, Vector2.zero);
            var im = rt.gameObject.AddComponent<Image>(); im.sprite = round; im.type = Image.Type.Sliced; im.color = Color.white;
            AddShadow(rt.gameObject, new Color(0.25f, 0.1f, 0.5f, 0.28f), new Vector2(0, -16));
            return rt;
        }

        void Chip(Transform parent, Vector2 aMin, Vector2 aMax, bool withStar, out Text value)
        {
            var rt = NewRect("Chip", parent, aMin, aMax, Vector2.zero, Vector2.zero);
            var im = rt.gameObject.AddComponent<Image>(); im.sprite = round; im.type = Image.Type.Sliced; im.color = new Color(1, 1, 1, 0.9f);
            AddShadow(rt.gameObject, new Color(0.25f, 0.1f, 0.5f, 0.22f), new Vector2(0, -8));
            var ic = NewRect("Icono", rt, new Vector2(0.06f, 0.5f), new Vector2(0.06f, 0.5f), Vector2.zero, Vector2.zero);
            ic.pivot = new Vector2(0, 0.5f); ic.sizeDelta = Vector2.one * 66f;
            var ii = ic.gameObject.AddComponent<Image>(); ii.sprite = star; ii.color = withStar ? Yellow : Orange; ii.raycastTarget = false;
            var cap = Label(rt, withStar ? "PUNTOS" : "MEJOR", 26, Purple, new Vector2(0.28f, 0.55f), new Vector2(0.95f, 0.95f)); cap.alignment = TextAnchor.MiddleLeft;
            value = Label(rt, "0", 48, Ink, new Vector2(0.28f, 0.05f), new Vector2(0.95f, 0.62f)); value.alignment = TextAnchor.MiddleLeft;
        }

        void Hero(Transform parent, string file, Vector2 anchor, float size, float phase)
        {
            var rt = NewRect("Heroe", parent, anchor, anchor, Vector2.zero, Vector2.zero);
            rt.sizeDelta = Vector2.one * size;
            var ring = rt.gameObject.AddComponent<Image>(); ring.sprite = circle; ring.color = Color.white;
            AddShadow(rt.gameObject, new Color(0.25f, 0.1f, 0.5f, 0.3f), new Vector2(0, -14));
            var ir = NewRect("Dibujo", rt, new Vector2(0.17f, 0.17f), new Vector2(0.83f, 0.83f), Vector2.zero, Vector2.zero);
            var raw = ir.gameObject.AddComponent<RawImage>(); raw.texture = Tex(file); raw.raycastTarget = false;
            bobs.Add(new Bob { rt = rt, basePos = Vector2.zero, phase = phase, amp = 14f });
        }

        void StyleText(Text t, string text, int size, Color color)
        {
            t.font = font; t.text = text; t.fontSize = size; t.color = color; t.fontStyle = FontStyle.Normal;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        Text Label(Transform parent, string text, int size, Color color, Vector2 aMin, Vector2 aMax)
        {
            var rt = NewRect("Texto", parent, aMin, aMax, Vector2.zero, Vector2.zero);
            var t = rt.gameObject.AddComponent<Text>(); StyleText(t, text, size, color); return t;
        }

        static void AddOutline(GameObject go, Color c, float d) { var o = go.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(d, -d); }
        static void AddShadow(GameObject go, Color c, Vector2 offset) { var s = go.AddComponent<Shadow>(); s.effectColor = c; s.effectDistance = offset; }

        RectTransform MakeButton(Transform parent, string label, Color color, Color dark, Vector2 aMin, Vector2 aMax, int size, UnityAction onClick)
        {
            var rt = NewRect("Boton", parent, aMin, aMax, Vector2.zero, Vector2.zero);
            var im = rt.gameObject.AddComponent<Image>(); im.sprite = round; im.type = Image.Type.Sliced; im.color = color;
            AddShadow(rt.gameObject, dark, new Vector2(0, -14));                  // "labio" 3D
            var b = rt.gameObject.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None; b.onClick.AddListener(onClick);
            var shine = NewRect("Brillo", rt, new Vector2(0.06f, 0.56f), new Vector2(0.94f, 0.92f), Vector2.zero, Vector2.zero);
            var si = shine.gameObject.AddComponent<Image>(); si.sprite = round; si.type = Image.Type.Sliced; si.color = new Color(1, 1, 1, 0.22f); si.raycastTarget = false;
            var t = Label(rt, label, size, Color.white, Vector2.zero, Vector2.one); AddOutline(t.gameObject, dark, 4f);

            var trig = rt.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trig, EventTriggerType.PointerDown, () => rt.localScale = Vector3.one * 0.94f);
            AddTrigger(trig, EventTriggerType.PointerUp, () => rt.localScale = Vector3.one);
            AddTrigger(trig, EventTriggerType.PointerExit, () => rt.localScale = Vector3.one);
            return rt;
        }

        static void AddTrigger(EventTrigger trig, EventTriggerType type, UnityAction act)
        {
            var e = new EventTrigger.Entry { eventID = type }; e.callback.AddListener(_ => act()); trig.triggers.Add(e);
        }

        Texture2D Tex(string file)
        {
            if (!tex.TryGetValue(file, out var t)) { t = Resources.Load<Texture2D>("Emojis/" + file); tex[file] = t; }
            return t;
        }

        void EnsureEventSystem()
        {
            if (EventSystem.current != null || Object.FindObjectsOfType<EventSystem>().Length > 0) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            go.AddComponent<InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        // =====================================================================
        //  Sprites, degradado y sonidos generados por codigo
        // =====================================================================
        static Color Hex(string h)
        {
            return new Color(System.Convert.ToInt32(h.Substring(0, 2), 16) / 255f, System.Convert.ToInt32(h.Substring(2, 2), 16) / 255f, System.Convert.ToInt32(h.Substring(4, 2), 16) / 255f, 1f);
        }

        static Texture2D MakeGradient(Color top, Color bottom)
        {
            var t = new Texture2D(2, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 256; y++) { var c = Color.Lerp(bottom, top, y / 255f); t.SetPixel(0, y, c); t.SetPixel(1, y, c); }
            t.Apply(); return t;
        }

        static Sprite MakeRounded(int size, int radius, bool sliced)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f));
                }
            t.SetPixels32(px); t.Apply();
            var border = sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero;
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        static Sprite MakeStar(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var v = new Vector2[10]; float R = size * 0.49f, r = R * 0.5f, cx = size * 0.5f, cy = size * 0.52f;
            for (int k = 0; k < 10; k++) { float a = Mathf.PI / 2f + k * Mathf.PI / 5f, rad = k % 2 == 0 ? R : r; v[k] = new Vector2(cx + Mathf.Cos(a) * rad, cy + Mathf.Sin(a) * rad); }
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 3; sy++) for (int sx = 0; sx < 3; sx++) if (Inside(v, x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f)) hit++;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 9));
                }
            t.SetPixels32(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static bool Inside(Vector2[] p, float x, float y)
        {
            bool c = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) c = !c;
            return c;
        }

        void BuildSounds()
        {
            sndOk = Tone("ok", new[] { 660f, 880f }, 0.09f);
            sndNo = Tone("no", new[] { 220f }, 0.14f);
            sndWin = Tone("win", new[] { 523f, 659f, 784f, 1047f }, 0.14f);
            sndLose = Tone("lose", new[] { 392f, 330f }, 0.18f);
            sndTick = Tone("tick", new[] { 1000f }, 0.06f);
        }

        static AudioClip Tone(string name, float[] notes, float noteLen)
        {
            const int rate = 44100;
            int per = (int)(rate * noteLen), n = per * notes.Length;
            var data = new float[n];
            for (int k = 0; k < notes.Length; k++)
                for (int i = 0; i < per; i++)
                {
                    float env = Mathf.Min(1f, i / 300f) * Mathf.Min(1f, (per - i) / 600f);
                    data[k * per + i] = Mathf.Sin(2f * Mathf.PI * notes[k] * i / rate) * 0.3f * env;
                }
            var clip = AudioClip.Create(name, n, 1, rate, false); clip.SetData(data, 0); return clip;
        }

        void Play(AudioClip c) { if (c) audioSrc.PlayOneShot(c); }
    }
}
