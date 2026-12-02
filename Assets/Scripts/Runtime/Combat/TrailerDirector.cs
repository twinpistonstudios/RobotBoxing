using System;
using System.Collections;
using System.IO;
using IronKnuckle.Core;
using IronKnuckle.Data;
using IronKnuckle.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IronKnuckle.Combat
{
    /// <summary>
    /// In-game film crew. Started from the command line of a desktop build:
    ///
    ///   -ikTrailer &lt;folder&gt;   records the cinematic trailer as numbered JPG frames (30 fps, fixed time step)
    ///   -ikShots &lt;folder&gt;     saves a handful of review stills of every screen and arena
    ///
    /// Fights are AI vs AI exhibitions (GameManager.DemoMode); the camera is driven by scripted shots that
    /// follow the robots, with title cards on top. The game quits when done.
    /// </summary>
    public class TrailerDirector : MonoBehaviour
    {
        private enum Mode { Trailer, Shots, NetHost, NetJoin }

        private Mode mode;
        private string outDir;
        private string joinAddress = "127.0.0.1";
        private int frame;
        private bool recording;
        private Canvas overlay;
        private Text titleText;
        private Text subText;
        private Image fade;
        private CanvasGroup titleGroup;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                bool trailer = args[i] == "-ikTrailer";
                bool shots = args[i] == "-ikShots";
                bool netHost = args[i] == "-ikNetHost";
                bool netJoin = args[i] == "-ikNetJoin";
                if (!trailer && !shots && !netHost && !netJoin) continue;
                var go = new GameObject("[TrailerDirector]");
                DontDestroyOnLoad(go);
                var d = go.AddComponent<TrailerDirector>();
                d.mode = trailer ? Mode.Trailer : shots ? Mode.Shots : netHost ? Mode.NetHost : Mode.NetJoin;
                string arg = i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : null;
                if (netJoin)
                {
                    d.joinAddress = arg ?? "127.0.0.1";
                    d.outDir = Path.Combine(Application.persistentDataPath, "NetTest");
                }
                else
                {
                    d.outDir = arg ?? Path.Combine(Application.persistentDataPath, mode2Folder(trailer, shots));
                }
                return;
            }
        }

        private static string mode2Folder(bool trailer, bool shots) => trailer ? "Trailer" : shots ? "Shots" : "NetTest";

        private void Start()
        {
            if (mode == Mode.NetHost || mode == Mode.NetJoin)
            {
                Directory.CreateDirectory(outDir);
                StartCoroutine(NetTest());
                return;
            }
            Directory.CreateDirectory(outDir);
            GameManager.DemoMode = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (mode == Mode.Trailer) Time.captureFramerate = 30;
            BuildOverlay();
            StartCoroutine(mode == Mode.Trailer ? Trailer() : Shots());
        }

        // ------------------------------------------------------------------ overlay

        private void BuildOverlay()
        {
            var go = new GameObject("TrailerOverlay");
            DontDestroyOnLoad(go);
            overlay = go.AddComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 500;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // letterbox bars for the cinema look
            for (int i = 0; i < 2; i++)
            {
                var bar = UIThemeHelper.CreatePanel(i == 0 ? "BarTop" : "BarBottom", go.transform, Color.black);
                var rt = bar.rectTransform;
                rt.anchorMin = new Vector2(0f, i == 0 ? 1f : 0f);
                rt.anchorMax = new Vector2(1f, i == 0 ? 1f : 0f);
                rt.pivot = new Vector2(0.5f, i == 0 ? 1f : 0f);
                rt.sizeDelta = new Vector2(0f, 110f);
                bar.raycastTarget = false;
            }

            var tg = UIThemeHelper.CreateUIObject("Titles", go.transform);
            UIThemeHelper.StretchFull((RectTransform)tg.transform);
            titleGroup = tg.AddComponent<CanvasGroup>();
            titleGroup.alpha = 0f;
            titleText = UIThemeHelper.CreateText("Title", tg.transform, "", 120, TextAnchor.MiddleCenter, Color.white);
            titleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var trt = titleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.45f);
            trt.anchorMax = new Vector2(1f, 0.65f);
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            var sh = titleText.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(5f, -5f);
            subText = UIThemeHelper.CreateText("Sub", tg.transform, "", 44, TextAnchor.MiddleCenter, UIThemeHelper.AccentGold);
            subText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var srt = subText.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.36f);
            srt.anchorMax = new Vector2(1f, 0.45f);
            srt.offsetMin = srt.offsetMax = Vector2.zero;
            subText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3f, -3f);

            fade = UIThemeHelper.CreatePanel("Fade", go.transform, Color.black);
            UIThemeHelper.StretchFull(fade.rectTransform);
            fade.raycastTarget = false;
            // titles draw above the fade so the end card stays visible on black
            tg.transform.SetAsLastSibling();
        }

        private IEnumerator Fade(float to, float seconds)
        {
            float from = fade.color.a;
            for (float t = 0f; t < seconds; t += CinemaTime.Delta)
            {
                fade.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            fade.color = new Color(0f, 0f, 0f, to);
        }

        private IEnumerator Title(string title, string sub, float hold, float fadeTime = 0.4f)
        {
            titleText.text = title;
            subText.text = sub;
            for (float t = 0f; t < fadeTime; t += CinemaTime.Delta) { titleGroup.alpha = t / fadeTime; yield return null; }
            titleGroup.alpha = 1f;
            yield return Wait(hold);
            for (float t = 0f; t < fadeTime; t += CinemaTime.Delta) { titleGroup.alpha = 1f - t / fadeTime; yield return null; }
            titleGroup.alpha = 0f;
        }

        private void ShowTitle(string title, string sub)
        {
            titleText.text = title;
            subText.text = sub;
            titleGroup.alpha = 1f;
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += CinemaTime.Delta) yield return null;
        }

        // ------------------------------------------------------------------ capture

        private void LateUpdate()
        {
            if (recording) StartCoroutine(CaptureFrame(Path.Combine(outDir, $"frame_{frame++:00000}.jpg")));
        }

        private static IEnumerator CaptureFrame(string path)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, tex.EncodeToJPG(92));
            Destroy(tex);
        }

        private IEnumerator Still(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(outDir, name + ".jpg"), tex.EncodeToJPG(90));
            Destroy(tex);
        }

        // ------------------------------------------------------------------ scenes

        private IEnumerator LoadAndWait(string scene)
        {
            var op = SceneManager.LoadSceneAsync(scene);
            while (!op.isDone) yield return null;
            yield return null;
            yield return null;
        }

        private static CombatManager Fight() => FindAnyObjectByType<CombatManager>();

        /// <summary>Cinematic camera work around a running AI-vs-AI fight.</summary>
        private IEnumerator FightCoverage(float seconds, int style)
        {
            var cm = Fight();
            if (cm == null) yield break;
            var cam = cm.cameraController;
            var a = cm.playerFighter.transform;
            var b = cm.opponentFighter.transform;
            Vector3 Mid() => (a.position + b.position) * 0.5f;
            Vector3 Side()
            {
                Vector3 d = b.position - a.position; d.y = 0f;
                return Vector3.Cross(Vector3.up, d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward);
            }

            using (cam.BeginCinematic())
            {
                float slice = seconds / 3f;
                switch (style % 3)
                {
                    case 0:
                        // sweeping wide orbit, then low ringside tracking, then tight two-shot
                        yield return cam.Shot(slice, u => Mid() + Quaternion.Euler(0f, -40f + u * 70f, 0f) * new Vector3(0f, 3.2f - u * 1.2f, -6.5f), u => Mid() + Vector3.up * 1.1f, 46f, 40f);
                        yield return cam.Shot(slice, u => Mid() + Side() * (3.4f - u * 0.4f) + Vector3.up * 0.75f + (b.position - a.position).normalized * (u - 0.5f) * 1.2f, u => Mid() + Vector3.up * 1.25f, 36f, 32f);
                        yield return cam.Shot(slice, u => a.position - (b.position - a.position).normalized * 1.6f + Side() * 0.7f + Vector3.up * 1.6f, u => b.position + Vector3.up * 1.4f, 34f, 30f);
                        break;
                    case 1:
                        // low hero angle on the opponent, broadcast side, high crane looking down
                        yield return cam.Shot(slice, u => b.position + (a.position - b.position).normalized * 2.2f + Side() * (u - 0.5f) * 2f + Vector3.up * 0.45f, u => b.position + Vector3.up * 1.6f, 40f, 34f);
                        yield return cam.Shot(slice, u => Mid() - Side() * 3.8f + Vector3.up * 1.1f, u => Mid() + Vector3.up * 1.2f, 38f, 34f);
                        yield return cam.Shot(slice, u => Mid() + Quaternion.Euler(0f, u * 90f, 0f) * new Vector3(0f, 6.5f, -3.5f), u => Mid() + Vector3.up * 0.8f, 44f, 40f);
                        break;
                    default:
                        // handheld-feeling close coverage
                        yield return cam.Shot(slice, u => b.position - (b.position - a.position).normalized * -1.5f - Side() * 0.8f + Vector3.up * 1.5f, u => a.position + Vector3.up * 1.4f, 34f, 30f);
                        yield return cam.Shot(slice, u => Mid() + Side() * 2.6f + Vector3.up * (0.5f + u * 0.6f), u => Mid() + Vector3.up * 1.3f, 30f, 36f);
                        yield return cam.Shot(slice, u => Mid() + Quaternion.Euler(0f, 150f + u * 60f, 0f) * new Vector3(0f, 1.4f, -4.2f), u => Mid() + Vector3.up * 1.1f, 40f, 36f);
                        break;
                }
            }
        }

        private IEnumerator ArenaSegment(ArenaType arena, string sub, float seconds, int style)
        {
            yield return LoadAndWait(ArenaCatalog.SceneName(arena));
            CrowdController.Instance?.Excite(0.6f);
            StartCoroutine(Fade(0f, 0.35f));
            StartCoroutine(Title(ArenaCatalog.DisplayName(arena), sub, 1.6f));
            yield return FightCoverage(seconds, style);
        }

        // ------------------------------------------------------------------ trailer

        private IEnumerator Trailer()
        {
            fade.color = Color.black;
            yield return LoadAndWait(ArenaCatalog.SceneName(ArenaType.SteelDome));
            recording = true;

            // cold open: slow crane over the dome while the title lands
            var cm = Fight();
            StartCoroutine(Fade(0f, 1.2f));
            if (cm != null)
            {
                var cam = cm.cameraController;
                StartCoroutine(Title("IRON KNUCKLE", "STEEL. SPARKS. KNOCKOUTS.", 2.6f, 0.6f));
                using (cam.BeginCinematic())
                {
                    yield return cam.Shot(4.2f, u => Quaternion.Euler(0f, -60f + u * 50f, 0f) * new Vector3(0f, 8f - u * 4.5f, -15f + u * 6f), u => new Vector3(0f, 1f, 0f), 52f, 42f);
                }
            }
            yield return FightCoverage(7.5f, 0);

            yield return Fade(1f, 0.3f);
            yield return ArenaSegment(ArenaType.RustBarn, "COUNTRY RULES. NO MERCY.", 8f, 1);
            yield return Fade(1f, 0.3f);
            yield return ArenaSegment(ArenaType.ScrapPit, "UNDERGROUND CAGE FIGHTS", 8f, 2);

            // garage: build and upgrade
            yield return Fade(1f, 0.3f);
            yield return LoadAndWait("Garage");
            StartCoroutine(Fade(0f, 0.35f));
            yield return Title("BUILD YOUR ROBOT", "84 PARTS  -  UPGRADES  -  SPECIAL MOVES", 2.6f);

            // online card over the dome
            yield return Fade(1f, 0.3f);
            yield return LoadAndWait(ArenaCatalog.SceneName(ArenaType.SteelDome));
            StartCoroutine(Fade(0f, 0.35f));
            StartCoroutine(Title("ONLINE VERSUS", "CHALLENGE YOUR FRIENDS", 2.2f));
            yield return FightCoverage(4.5f, 1);

            // finale: force a knockout for the slow-motion cinematic
            cm = Fight();
            if (cm != null)
            {
                cm.opponentFighter.DebugSetHealth(1f);
                cm.playerFighter.DebugSetHealth(cm.playerFighter.MaxHp);
                float t = 0f;
                while (!cm.MatchOver && t < 8f)
                {
                    t += CinemaTime.Delta;
                    yield return null;
                }
                yield return Wait(3.2f);
            }

            yield return Fade(1f, 0.5f);
            ShowTitle("IRON KNUCKLE", "ROBOT BOXING  -  ANDROID & PC");
            yield return Wait(3f);
            recording = false;
            yield return null;
            Application.Quit();
        }

        // ------------------------------------------------------------------ online self-test

        /// <summary>
        /// Two desktop instances fight each other over UDP: one with -ikNetHost [folder], one with
        /// -ikNetJoin [ip]. The client walks in and throws jabs; both log what they saw and quit.
        /// </summary>
        private IEnumerator NetTest()
        {
            yield return LoadAndWait("MainMenu");
            var gm = GameManager.Instance;
            var session = NetSession.Ensure();
            session.OnMatchReady += () => gm.StartOnlineMatch(session.Arena);
            var me = NetLoadout.FromSave(gm);
            me.name = mode == Mode.NetHost ? "HOST BOT" : "CLIENT BOT";
            bool started = mode == Mode.NetHost ? session.StartHost(me, ArenaType.RustBarn) : session.StartJoin(joinAddress, me);
            Debug.Log($"[NetTest] role={mode} started={started} status={session.Status}");

            float wait = 0f;
            while (!session.IsConnected && wait < 40f) { wait += CinemaTime.Delta; yield return null; }
            Debug.Log($"[NetTest] connected={session.IsConnected} after {wait:0.0}s remote={(session.RemoteLoadout != null ? session.RemoteLoadout.name : "-")}");
            if (!session.IsConnected) { Application.Quit(); yield break; }

            // wait for the arena and the intro cinematic
            CombatManager cm = null;
            while (cm == null) { cm = Fight(); yield return null; }
            yield return Wait(9f);
            Debug.Log($"[NetTest] mode={cm.Mode} matchActive={cm.MatchActive} round={cm.CurrentRound}");

            float t = 0f, jab = 0f;
            float startOppHp = cm.opponentFighter.CurrentHp;
            while (t < 14f && !session.ConnectionLost)
            {
                t += CinemaTime.Delta;
                if (mode == Mode.NetJoin)
                {
                    Vector3 toOpp = cm.opponentFighter.transform.position - cm.playerFighter.transform.position;
                    toOpp.y = 0f;
                    cm.playerFighter.SetMoveDirection(toOpp.magnitude > 1.5f ? toOpp.normalized : Vector3.zero);
                    jab -= CinemaTime.Delta;
                    if (jab <= 0f)
                    {
                        jab = 0.45f;
                        cm.playerFighter.PressPunch(Data.PunchType.LeftJab);
                    }
                }
                yield return null;
            }
            yield return Still("net_" + (mode == Mode.NetHost ? "host" : "client"));
            Debug.Log($"[NetTest] RESULT role={mode} mode={cm.Mode} timer={cm.RoundTimer:0.0} myHp={cm.playerFighter.CurrentHp:0} oppHp={cm.opponentFighter.CurrentHp:0} oppHpStart={startOppHp:0} " +
                      $"myPos={cm.playerFighter.transform.position} oppPos={cm.opponentFighter.transform.position} lost={session.ConnectionLost}");
            yield return Wait(1f);
            Application.Quit();
        }

        // ------------------------------------------------------------------ review stills

        private IEnumerator Shots()
        {
            fade.color = new Color(0f, 0f, 0f, 0f);
            foreach (Transform c in overlay.transform)
            {
                if (c.name.StartsWith("Bar")) c.gameObject.SetActive(false);
            }

            GameManager.DemoMode = false;
            yield return LoadAndWait("MainMenu");
            yield return Wait(2f);
            yield return Still("01_menu");
            yield return LoadAndWait("Garage");
            yield return Wait(2f);
            yield return Still("02_garage");
            GameManager.DemoMode = true;

            int n = 3;
            foreach (ArenaType arena in Enum.GetValues(typeof(ArenaType)))
            {
                yield return LoadAndWait(ArenaCatalog.SceneName(arena));
                var cm = Fight();
                yield return Wait(1.5f);
                if (cm != null)
                {
                    var cam = cm.cameraController;
                    using (cam.BeginCinematic())
                    {
                        Vector3 mid = (cm.playerFighter.transform.position + cm.opponentFighter.transform.position) * 0.5f;
                        cam.SetShot(mid + new Vector3(-5f, 3.5f, -8f), mid + Vector3.up, 50f);
                        yield return Wait(0.3f);
                        yield return Still($"{n:00}_{arena}_wide");
                        cam.SetShot(mid + new Vector3(3.4f, 0.8f, 0.4f), mid + Vector3.up * 1.2f, 36f);
                        yield return Wait(0.3f);
                        yield return Still($"{n:00}_{arena}_ringside");
                        cam.SetShot(new Vector3(0f, 1.6f, 4.9f), new Vector3(0f, 1.6f, 8f), 40f);
                        yield return Wait(0.3f);
                        yield return Still($"{n:00}_{arena}_crowd");
                    }
                    yield return Wait(2.5f);
                    yield return Still($"{n:00}_{arena}_gameplay");
                }
                n++;
            }
            Application.Quit();
        }
    }
}
