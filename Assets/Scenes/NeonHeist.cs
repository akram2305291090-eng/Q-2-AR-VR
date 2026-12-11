// =====================================================================================
//  NEON HEIST  -  a top-down stealth maze game (single file, zero setup)
//
//  HOW TO USE
//    1. Put this file anywhere inside your Unity project's Assets folder.
//    2. Open an empty scene (File > New Scene) and press Play. Nothing else is needed:
//       the camera, light, maze, guards, UI and sounds are all created from code.
//    3. To disable the auto-start later, set AutoStart = false below (or delete the file).
//
//  CONTROLS   WASD / Arrow keys = move      SPACE = dash      R = retry      SPACE = confirm
//
//  Works with the old Input Manager and the new Input System, and with Built-in or URP.
// =====================================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NeonHeist
{
    public enum RunState { Ready, Running, Won, Lost }

    // ------------------------------------------------------------------ palette
    static class Pal
    {
        public static readonly Color Bg      = new Color32(0x0A, 0x0E, 0x1E, 255);
        public static readonly Color FloorA  = new Color32(0x16, 0x1E, 0x3A, 255);
        public static readonly Color FloorB  = new Color32(0x1D, 0x27, 0x4A, 255);
        public static readonly Color Wall    = new Color32(0x3A, 0x46, 0x7C, 255);
        public static readonly Color Player  = new Color32(0xFF, 0xC9, 0x3C, 255);
        public static readonly Color Patrol  = new Color32(0x2F, 0xE0, 0xFF, 255);
        public static readonly Color Sentry  = new Color32(0xB1, 0x6B, 0xFF, 255);
        public static readonly Color Alarm   = new Color32(0xFF, 0x3B, 0x4E, 255);
        public static readonly Color Goal    = new Color32(0x3B, 0xFF, 0x8C, 255);
        public static readonly Color Shard   = new Color32(0xFF, 0xE0, 0x6B, 255);
        public static readonly Color Text    = new Color32(0xEA, 0xF2, 0xFF, 255);
    }

    // ------------------------------------------------------------------ input (old + new system)
    static class Inp
    {
        public static Vector2 Move()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return Vector2.zero;
            float x = 0, y = 0;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) x += 1;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) x -= 1;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) y += 1;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) y -= 1;
            return new Vector2(x, y);
#else
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
        }

        public static bool Dash()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && (k.spaceKey.wasPressedThisFrame || k.leftShiftKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift);
#endif
        }

        public static bool Confirm()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
#endif
        }

        public static bool AnyPress()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            var m = Mouse.current;
            return (k != null && k.anyKey.wasPressedThisFrame)
                || (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame));
#else
            return Input.anyKeyDown;
#endif
        }

        public static bool Retry()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && k.rKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }
    }

    // ------------------------------------------------------------------ procedural audio
    static class Synth
    {
        const int SR = 22050;

        // wave: 0 sine, 1 square, 2 noise
        public static AudioClip Tone(string name, float f0, float f1, float dur, float vol, int wave)
        {
            int n = Mathf.Max(1, (int)(SR * dur));
            var d = new float[n];
            float phase = 0f;
            var rnd = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float f = Mathf.Lerp(f0, f1, t);
                phase += 2f * Mathf.PI * f / SR;
                float s;
                if (wave == 0) s = Mathf.Sin(phase);
                else if (wave == 1) s = Mathf.Sin(phase) >= 0 ? 0.6f : -0.6f;
                else s = (float)(rnd.NextDouble() * 2.0 - 1.0);
                float env = Mathf.Min(1f, i / 200f) * (1f - t) * (1f - t);
                d[i] = s * env * vol;
            }
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        public static AudioClip Arp(string name, float[] freqs, float noteLen, float vol)
        {
            int per = (int)(SR * noteLen);
            var d = new float[per * freqs.Length];
            for (int k = 0; k < freqs.Length; k++)
                for (int i = 0; i < per; i++)
                {
                    float tl = i / (float)SR;
                    float env = Mathf.Min(1f, i / 150f) * Mathf.Pow(1f - i / (float)per, 1.5f);
                    d[k * per + i] = Mathf.Sin(2f * Mathf.PI * freqs[k] * tl) * env * vol;
                }
            var c = AudioClip.Create(name, d.Length, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        public static AudioClip Music()
        {
            float[] bass = { 55f, 55f, 65.4f, 55f, 73.4f, 55f, 65.4f, 49f, 55f, 55f, 65.4f, 55f, 82.4f, 73.4f, 65.4f, 49f };
            float step = 0.25f;
            int per = (int)(SR * step);
            var d = new float[per * bass.Length];
            for (int k = 0; k < bass.Length; k++)
                for (int i = 0; i < per; i++)
                {
                    float tl = i / (float)SR;
                    float env = Mathf.Min(1f, i / 200f) * Mathf.Pow(1f - i / (float)per, 2f);
                    float s = Mathf.Sin(2f * Mathf.PI * bass[k] * tl) * 0.55f;
                    s += (Mathf.Sin(2f * Mathf.PI * bass[k] * tl) >= 0 ? 0.08f : -0.08f);
                    if (k % 2 == 1) s += Mathf.Sin(2f * Mathf.PI * bass[k] * 4f * tl) * 0.12f * env;
                    d[k * per + i] = s * env;
                }
            var c = AudioClip.Create("music", d.Length, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }
    }

    // ------------------------------------------------------------------ tiny helpers
    class Spinner : MonoBehaviour
    {
        public float spin = 90f, bob = 0f, bobSpeed = 3f, pulse = 0f;
        Vector3 p0, s0;
        void Start() { p0 = transform.localPosition; s0 = transform.localScale; }
        void Update()
        {
            transform.Rotate(0, spin * Time.deltaTime, 0, Space.World);
            if (bob > 0f) transform.localPosition = p0 + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bob);
            if (pulse > 0f) transform.localScale = s0 * (1f + Mathf.Sin(Time.time * 4f) * pulse);
        }
    }

    class Debris : MonoBehaviour
    {
        public Vector3 vel;
        public float life = 0.7f;
        float t;
        Vector3 s0;
        void Start() { s0 = transform.localScale; }
        void Update()
        {
            t += Time.deltaTime;
            vel += Vector3.down * 14f * Time.deltaTime;
            transform.position += vel * Time.deltaTime;
            transform.localScale = s0 * Mathf.Clamp01(1f - t / life);
            if (t >= life) Destroy(gameObject);
        }
    }

    // ------------------------------------------------------------------ guards
    class Guard : MonoBehaviour
    {
        public GameManager gm;
        public bool sentry;
        public Vector3[] route;
        public float speed, radius, angle, spin;
        public Color baseColor;
        public float meter;           // 0..1 detection
        public Material fanMat;

        int idx; int dir = 1;
        float heading;

        public void Begin(float startHeading) { heading = startHeading; ApplyHeading(); }

        void ApplyHeading() { transform.rotation = Quaternion.Euler(0, heading, 0); }

        void Update()
        {
            if (gm.State != RunState.Running) return;
            float dt = Time.deltaTime;

            if (sentry)
            {
                heading += spin * dt;
            }
            else if (route != null && route.Length > 1)
            {
                Vector3 target = route[idx];
                Vector3 to = target - transform.position; to.y = 0;
                if (to.magnitude < 0.08f)
                {
                    if (idx + dir >= route.Length || idx + dir < 0) dir = -dir;
                    idx += dir;
                }
                else
                {
                    Vector3 step = to.normalized * Mathf.Min(speed * dt, to.magnitude);
                    transform.position += step;
                    float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    heading = Mathf.MoveTowardsAngle(heading, want, 540f * dt);
                }
            }
            ApplyHeading();

            // ---- sensing
            Vector3 pp = gm.PlayerPos;
            Vector3 d = pp - transform.position; d.y = 0;
            float dist = d.magnitude;

            bool seen = false;
            if (gm.GraceOver && dist <= radius)
            {
                bool inCone = angle >= 359f || Vector3.Angle(transform.forward, d) <= angle * 0.5f;
                if (inCone)
                {
                    Vector3 a = transform.position + Vector3.up * 0.5f;
                    Vector3 b = pp + Vector3.up * 0.5f;
                    RaycastHit hit;
                    if (Physics.Linecast(a, b, out hit))
                        seen = hit.collider.gameObject == gm.PlayerObject;
                    else seen = true;
                }
            }

            if (seen)
            {
                float gain = 1.1f + (1f - dist / radius) * 1.6f;
                if (gm.PlayerDashing) gain *= 0.35f;
                meter += gain * dt;
            }
            else meter -= 0.9f * dt;
            meter = Mathf.Clamp01(meter);

            fanMat.color = Color.Lerp(baseColor, Pal.Alarm, meter);

            if (meter >= 1f) gm.Lose("SPOTTED!", "A guard raised the alarm.");
            else if (gm.GraceOver && dist < 0.95f) gm.Lose("CAUGHT!", "You ran into a guard.");
        }
    }

    // ------------------------------------------------------------------ the game
    public class GameManager : MonoBehaviour
    {
        public const bool AutoStart = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!AutoStart) return;
            if (FindFirstObjectByTypeSafe() != null) return;
            new GameObject("Neon Heist").AddComponent<GameManager>();
        }

        static GameManager FindFirstObjectByTypeSafe()
        {
            var go = GameObject.Find("Neon Heist");
            return go != null ? go.GetComponent<GameManager>() : null;
        }

        // ---- run state (single owner)
        public RunState State { get; private set; } = RunState.Ready;
        public event System.Action<RunState> StateChanged;
        public Vector3 PlayerPos { get { return player != null ? player.position : Vector3.zero; } }
        public GameObject PlayerObject { get { return player != null ? player.gameObject : null; } }
        public bool PlayerDashing { get { return dashT > 0f; } }
        public bool GraceOver { get { return graceT <= 0f; } }

        // ---- tuning
        const float CS = 4f, WALL_H = 2.2f, WALL_T = 0.35f;
        const float MOVE_SPEED = 6.5f, DASH_SPEED = 19f, DASH_TIME = 0.16f, DASH_COOLDOWN = 1.1f;
        const float SHARD_TIME_BONUS = 3f;

        // ---- level data
        int level = 1, cols, rows;
        float W, H;
        bool[,] vW, hW;
        int[,] dist;
        Vector2Int goalCell;
        Transform root;
        readonly List<Guard> guards = new List<Guard>();
        readonly List<Transform> shards = new List<Transform>();
        int shardsGot, shardsTotal;

        // ---- player
        Transform player;
        CharacterController cc;
        Renderer playerRend;
        TrailRenderer trail;
        Vector3 faceDir = Vector3.forward, dashDir;
        float dashT, dashCd, graceT;
        Vector3 goalPos;

        // ---- run numbers
        float timeLeft, timeLimit, shake, tickT;
        int score, scoreAtLevelStart, best;

        // ---- scene bits
        Camera cam;
        Material sprMat, wallMat, floorMat;
        Texture2D checker;

        // ---- ui
        Font font;
        Text timerTx, levelTx, shardTx, dashTx, ovTitle, ovSub, ovHint;
        Image ovPanel, vignette;

        // ---- audio
        AudioSource sfx, music;
        AudioClip cPick, cDash, cWin, cLose, cTick, cStart;

        // ============================================================ setup
        void Awake()
        {
            best = PlayerPrefs.GetInt("neonheist_best", 1);
            Application.targetFrameRate = 60;

            SetupCamera();
            SetupLight();
            SetupAudio();
            SetupUI();
            BuildLevel();
            SetState(RunState.Ready);
            ShowReady();
        }

        void SetupCamera()
        {
            foreach (var c in Camera.allCameras) c.enabled = false;
            var go = new GameObject("Heist Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Pal.Bg;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            go.AddComponent<AudioListener>();
            cam.transform.rotation = Quaternion.Euler(60f, 0f, 0f);
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (l.gameObject != go) l.enabled = false;
        }

        void SetupLight()
        {
            var lg = new GameObject("Sun");
            var l = lg.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(0.85f, 0.9f, 1f);
            l.intensity = 1.15f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.8f;
            lg.transform.rotation = Quaternion.Euler(52f, -28f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.30f, 0.34f, 0.52f);
        }

        // Sound is disabled: no music, no sound effects.
        void SetupAudio() { }

        void Play(AudioClip c, float v = 1f) { }

        // ============================================================ materials
        Shader Sh(string n) { return Shader.Find(n); }

        Material Lit(Color c, float emit = 0f, float smooth = 0.25f)
        {
            bool srp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
            Shader s = srp ? Sh("Universal Render Pipeline/Lit") : Sh("Standard");
            if (s == null) s = Sh("Standard");
            if (s == null) s = Sh("Sprites/Default");
            var m = new Material(s);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (emit > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emit);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return m;
        }

        Material Unlit(Color c)
        {
            Shader s = Sh("Sprites/Default");
            if (s == null) s = Sh("Unlit/Color");
            var m = new Material(s);
            m.color = c;
            return m;
        }

        GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, bool collider)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) { var col = g.GetComponent<Collider>(); if (col != null) Destroy(col); }
            return g;
        }

        // vision fan: angle 360 = disc. Radial alpha gradient baked into vertex colors.
        Mesh MakeFan(float radius, float angleDeg, int seg)
        {
            var m = new Mesh();
            var v = new Vector3[seg + 2];
            var c = new Color[seg + 2];
            var tri = new int[seg * 3];
            v[0] = Vector3.zero; c[0] = new Color(1, 1, 1, 0.10f);
            for (int i = 0; i <= seg; i++)
            {
                float a = (-angleDeg * 0.5f + angleDeg * i / seg) * Mathf.Deg2Rad;
                v[i + 1] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius;
                c[i + 1] = new Color(1, 1, 1, 0.42f);
            }
            for (int i = 0; i < seg; i++) { tri[i * 3] = 0; tri[i * 3 + 1] = i + 1; tri[i * 3 + 2] = i + 2; }
            m.vertices = v; m.colors = c; m.triangles = tri;
            m.RecalculateBounds();
            return m;
        }

        // ============================================================ level generation
        Vector3 C(int x, int y) { return new Vector3((x + 0.5f) * CS - W * 0.5f, 0f, (y + 0.5f) * CS - H * 0.5f); }

        List<Vector2Int> Open(int x, int y)
        {
            var r = new List<Vector2Int>(4);
            if (x + 1 < cols && !vW[x + 1, y]) r.Add(new Vector2Int(x + 1, y));
            if (x - 1 >= 0 && !vW[x, y]) r.Add(new Vector2Int(x - 1, y));
            if (y + 1 < rows && !hW[x, y + 1]) r.Add(new Vector2Int(x, y + 1));
            if (y - 1 >= 0 && !hW[x, y]) r.Add(new Vector2Int(x, y - 1));
            return r;
        }

        static void Shuffle<T>(IList<T> l, System.Random rng)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); T t = l[i]; l[i] = l[j]; l[j] = t; }
        }

        void GenMaze(System.Random rng)
        {
            vW = new bool[cols + 1, rows];
            hW = new bool[cols, rows + 1];
            for (int i = 0; i <= cols; i++) for (int j = 0; j < rows; j++) vW[i, j] = true;
            for (int i = 0; i < cols; i++) for (int j = 0; j <= rows; j++) hW[i, j] = true;

            var seen = new bool[cols, rows];
            var st = new Stack<Vector2Int>();
            st.Push(new Vector2Int(0, 0)); seen[0, 0] = true;
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            while (st.Count > 0)
            {
                var cur = st.Peek();
                var opts = new List<Vector2Int>();
                foreach (var d in dirs)
                {
                    int nx = cur.x + d.x, ny = cur.y + d.y;
                    if (nx >= 0 && ny >= 0 && nx < cols && ny < rows && !seen[nx, ny]) opts.Add(d);
                }
                if (opts.Count == 0) { st.Pop(); continue; }
                var pick = opts[rng.Next(opts.Count)];
                int tx = cur.x + pick.x, ty = cur.y + pick.y;
                if (pick.x == 1) vW[cur.x + 1, cur.y] = false;
                else if (pick.x == -1) vW[cur.x, cur.y] = false;
                else if (pick.y == 1) hW[cur.x, cur.y + 1] = false;
                else hW[cur.x, cur.y] = false;
                seen[tx, ty] = true;
                st.Push(new Vector2Int(tx, ty));
            }

            // knock out a few walls so there are loops (more routes, less frustrating dead ends)
            int extra = cols * rows / 4;
            for (int k = 0; k < extra; k++)
            {
                if (rng.Next(2) == 0 && cols > 1) vW[rng.Next(1, cols), rng.Next(rows)] = false;
                else if (rows > 1) hW[rng.Next(cols), rng.Next(1, rows)] = false;
            }

            // BFS distances from start (0,0)
            dist = new int[cols, rows];
            for (int i = 0; i < cols; i++) for (int j = 0; j < rows; j++) dist[i, j] = -1;
            var q = new Queue<Vector2Int>();
            q.Enqueue(new Vector2Int(0, 0)); dist[0, 0] = 0;
            goalCell = new Vector2Int(0, 0);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (dist[c.x, c.y] > dist[goalCell.x, goalCell.y]) goalCell = c;
                foreach (var n in Open(c.x, c.y))
                    if (dist[n.x, n.y] < 0) { dist[n.x, n.y] = dist[c.x, c.y] + 1; q.Enqueue(n); }
            }
        }

        void BuildLevel()
        {
            if (root != null) Destroy(root.gameObject);
            root = new GameObject("Level " + level).transform;
            guards.Clear(); shards.Clear(); shardsGot = 0;
            dashT = 0; dashCd = 0; shake = 0;

            var rng = new System.Random(1000 + level * 37);   // same level = same maze, so retries are fair
            cols = Mathf.Min(6 + level, 12);
            rows = Mathf.Min(4 + (level + 1) / 2, 8);
            W = cols * CS; H = rows * CS;
            GenMaze(rng);

            // ---------- floor
            if (checker == null)
            {
                checker = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                checker.filterMode = FilterMode.Point;
                checker.wrapMode = TextureWrapMode.Repeat;
                checker.SetPixels(new[] { Pal.FloorA, Pal.FloorB, Pal.FloorB, Pal.FloorA });
                checker.Apply();
            }
            floorMat = Lit(Color.white, 0f, 0.15f);
            floorMat.mainTexture = checker;
            floorMat.mainTextureScale = new Vector2(cols, rows);
            if (floorMat.HasProperty("_BaseMap")) { floorMat.SetTexture("_BaseMap", checker); floorMat.SetTextureScale("_BaseMap", new Vector2(cols, rows)); }
            var floor = Prim(PrimitiveType.Quad, "Floor", root, Vector3.zero, new Vector3(W, H, 1f), floorMat, false);
            floor.transform.rotation = Quaternion.Euler(90, 0, 0);

            // ---------- walls
            wallMat = Lit(Pal.Wall, 0.12f, 0.3f);
            var walls = new GameObject("Walls").transform; walls.SetParent(root, false);
            for (int i = 0; i <= cols; i++)
                for (int j = 0; j < rows; j++)
                    if (vW[i, j])
                        Prim(PrimitiveType.Cube, "W", walls, new Vector3(i * CS - W * 0.5f, WALL_H * 0.5f, (j + 0.5f) * CS - H * 0.5f),
                             new Vector3(WALL_T, WALL_H, CS + WALL_T), wallMat, true);
            for (int i = 0; i < cols; i++)
                for (int j = 0; j <= rows; j++)
                    if (hW[i, j])
                        Prim(PrimitiveType.Cube, "W", walls, new Vector3((i + 0.5f) * CS - W * 0.5f, WALL_H * 0.5f, j * CS - H * 0.5f),
                             new Vector3(CS + WALL_T, WALL_H, WALL_T), wallMat, true);

            sprMat = Unlit(Color.white);

            // ---------- goal
            goalPos = C(goalCell.x, goalCell.y);
            var goal = new GameObject("Goal").transform; goal.SetParent(root, false); goal.position = goalPos;
            AddFan(goal, 1.7f, 360f, 40, Pal.Goal, 0.06f);
            var ring = Prim(PrimitiveType.Cylinder, "Pole", goal, new Vector3(0.0f, 0.7f, 0f), new Vector3(0.09f, 0.7f, 0.09f), Lit(Color.white, 0f, 0.5f), false);
            var flag = Prim(PrimitiveType.Cube, "Flag", goal, new Vector3(0.45f, 1.25f, 0f), new Vector3(0.9f, 0.5f, 0.05f), Lit(Pal.Alarm, 0.8f), false);
            flag.AddComponent<Spinner>().spin = 0f;
            var gl = new GameObject("GoalGlow").AddComponent<Light>();
            gl.transform.SetParent(goal, false); gl.transform.localPosition = new Vector3(0, 1.2f, 0);
            gl.type = LightType.Point; gl.color = Pal.Goal; gl.range = 6f; gl.intensity = 2f;

            // ---------- player
            var pgo = new GameObject("Player");
            pgo.transform.SetParent(root, false);
            pgo.transform.position = C(0, 0);
            cc = pgo.AddComponent<CharacterController>();
            cc.height = 1f; cc.radius = 0.38f; cc.center = new Vector3(0, 0.5f, 0); cc.stepOffset = 0.05f; cc.skinWidth = 0.03f;
            player = pgo.transform;
            var pm = Lit(Pal.Player, 0.55f, 0.4f);
            var body = Prim(PrimitiveType.Cube, "Body", player, new Vector3(0, 0.5f, 0), new Vector3(0.78f, 0.78f, 0.78f), pm, false);
            playerRend = body.GetComponent<Renderer>();
            Prim(PrimitiveType.Cube, "Visor", body.transform, new Vector3(0, 0.12f, 0.52f), new Vector3(0.72f, 0.22f, 0.1f), Lit(new Color(0.06f, 0.07f, 0.12f), 0f, 0.8f), false);
            var pl = new GameObject("PlayerGlow").AddComponent<Light>();
            pl.transform.SetParent(player, false); pl.transform.localPosition = new Vector3(0, 1.6f, 0);
            pl.type = LightType.Point; pl.color = new Color(1f, 0.85f, 0.5f); pl.range = 7f; pl.intensity = 2.2f;
            trail = pgo.AddComponent<TrailRenderer>();
            trail.time = 0.35f; trail.startWidth = 0.55f; trail.endWidth = 0f;
            trail.material = Unlit(Color.white);
            trail.startColor = new Color(1f, 0.8f, 0.25f, 0.55f); trail.endColor = new Color(1f, 0.8f, 0.25f, 0f);
            trail.alignment = LineAlignment.TransformZ;
            trail.transform.position = player.position + Vector3.up * 0.06f;
            faceDir = Vector3.forward;
            graceT = 1.5f;

            // ---------- candidate cells
            var used = new HashSet<int>();
            used.Add(0); used.Add(goalCell.x + goalCell.y * cols);
            var far = new List<Vector2Int>();
            for (int i = 0; i < cols; i++) for (int j = 0; j < rows; j++)
                    if (dist[i, j] >= 4 && !(i == goalCell.x && j == goalCell.y)) far.Add(new Vector2Int(i, j));
            Shuffle(far, rng);

            // ---------- patrol guards
            int patrols = Mathf.Min(2 + level, 8);
            int sentries = Mathf.Min((level + 1) / 2, 4);
            int fi = 0;
            for (int g = 0; g < patrols && fi < far.Count; g++, fi++)
            {
                var cell = far[fi];
                used.Add(cell.x + cell.y * cols);
                SpawnGuard(false, cell, rng);
            }
            for (int g = 0; g < sentries && fi < far.Count; g++, fi++)
            {
                var cell = far[fi];
                if (used.Contains(cell.x + cell.y * cols)) { g--; continue; }
                used.Add(cell.x + cell.y * cols);
                SpawnGuard(true, cell, rng);
            }

            // ---------- shards (prefer dead ends)
            var spots = new List<Vector2Int>();
            for (int i = 0; i < cols; i++) for (int j = 0; j < rows; j++)
                    if (dist[i, j] >= 3 && !used.Contains(i + j * cols) && Open(i, j).Count == 1) spots.Add(new Vector2Int(i, j));
            Shuffle(spots, rng);
            var rest = new List<Vector2Int>();
            for (int i = 0; i < cols; i++) for (int j = 0; j < rows; j++)
                    if (dist[i, j] >= 3 && !used.Contains(i + j * cols) && Open(i, j).Count > 1) rest.Add(new Vector2Int(i, j));
            Shuffle(rest, rng);
            spots.AddRange(rest);
            shardsTotal = Mathf.Min(3 + level / 2, spots.Count);
            var shardMat = Lit(Pal.Shard, 1.0f, 0.6f);
            for (int s = 0; s < shardsTotal; s++)
            {
                var sp = C(spots[s].x, spots[s].y);
                var sh = Prim(PrimitiveType.Cube, "Shard", root, sp + new Vector3(0, 0.9f, 0), new Vector3(0.42f, 0.42f, 0.42f), shardMat, false);
                sh.transform.rotation = Quaternion.Euler(45f, 0f, 45f);
                var spin = sh.AddComponent<Spinner>(); spin.spin = 140f; spin.bob = 0.15f;
                shards.Add(sh.transform);
            }

            // ---------- timer
            timeLimit = 35f + cols * rows * 0.8f;
            timeLeft = timeLimit;
            scoreAtLevelStart = score;
            RefreshHUD();
        }

        void AddFan(Transform parent, float radius, float angle, int seg, Color tint, float y)
        {
            var go = new GameObject("Fan");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, y, 0);
            go.AddComponent<MeshFilter>().sharedMesh = MakeFan(radius, angle, seg);
            var mr = go.AddComponent<MeshRenderer>();
            var m = new Material(sprMat); m.color = tint;
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        void SpawnGuard(bool sentry, Vector2Int cell, System.Random rng)
        {
            var go = new GameObject(sentry ? "Sentry" : "Patrol");
            go.transform.SetParent(root, false);
            go.transform.position = C(cell.x, cell.y);
            var g = go.AddComponent<Guard>();
            g.gm = this; g.sentry = sentry;
            g.baseColor = sentry ? Pal.Sentry : Pal.Patrol;
            g.radius = sentry ? 6.5f : 3.1f;
            g.angle = sentry ? 70f : 360f;
            g.spin = sentry ? (rng.Next(2) == 0 ? 50f : -50f) : 0f;
            g.speed = 2.3f + 0.15f * level;

            if (!sentry)
            {
                // random walk through open corridors -> patrol route that respects walls
                int steps = rng.Next(3, 7);
                var pts = new List<Vector3> { C(cell.x, cell.y) };
                int x = cell.x, y = cell.y, px = -1, py = -1;
                for (int s = 0; s < steps; s++)
                {
                    var nb = Open(x, y);
                    if (nb.Count > 1) nb.RemoveAll(n => n.x == px && n.y == py);
                    var nx = nb[rng.Next(nb.Count)];
                    px = x; py = y; x = nx.x; y = nx.y;
                    pts.Add(C(x, y));
                }
                g.route = pts.ToArray();
            }

            // visuals
            var matBody = Lit(g.baseColor, 0.9f, 0.5f);
            GameObject b;
            if (sentry)
            {
                b = Prim(PrimitiveType.Cube, "Body", go.transform, new Vector3(0, 0.55f, 0), new Vector3(0.85f, 0.85f, 0.85f), matBody, false);
                b.transform.localRotation = Quaternion.Euler(0, 45f, 0);
            }
            else
            {
                b = Prim(PrimitiveType.Capsule, "Body", go.transform, new Vector3(0, 0.6f, 0), new Vector3(0.75f, 0.6f, 0.75f), matBody, false);
            }
            Prim(PrimitiveType.Sphere, "Eye", go.transform, new Vector3(0, 0.75f, 0.4f), new Vector3(0.22f, 0.22f, 0.22f), Lit(Color.white, 1.2f, 0.6f), false);
            AddFan(go.transform, g.radius, g.angle, sentry ? 28 : 48, g.baseColor, 0.07f);
            g.fanMat = go.transform.Find("Fan").GetComponent<MeshRenderer>().sharedMaterial;
            g.Begin((float)rng.Next(0, 360));
            guards.Add(g);
        }

        // ============================================================ game flow
        void SetState(RunState s)
        {
            State = s;
            if (StateChanged != null) StateChanged(s);
        }

        void StartRun()
        {
            graceT = 1.5f;
            SetState(RunState.Running);
            HideOverlay();
            Play(cStart);
        }

        public void Lose(string title, string why)
        {
            if (State != RunState.Running) return;
            SetState(RunState.Lost);
            shake = 0.6f;
            if (playerRend != null) playerRend.material.color = Pal.Alarm;
            Pop(player.position + Vector3.up * 0.5f, Pal.Alarm, 22);
            Play(cLose);
            ShowOverlay("GAME OVER", "", "Press to try again", Pal.Alarm, true);
        }

        void Win()
        {
            if (State != RunState.Running) return;
            SetState(RunState.Won);
            int bonus = Mathf.CeilToInt(timeLeft) * 10;
            score += 500 + bonus;
            if (level + 1 > best) { best = level + 1; PlayerPrefs.SetInt("neonheist_best", best); PlayerPrefs.Save(); }
            Pop(goalPos + Vector3.up * 0.8f, Pal.Goal, 30);
            Play(cWin);
            ShowOverlay("LEVEL " + level + " CLEARED", "Exit bonus +500    Time bonus +" + bonus + "\nScore " + score, "Press SPACE for the next level", Pal.Goal, true);
            RefreshHUD();
        }

        void Update()
        {
            switch (State)
            {
                case RunState.Ready:
                    if (Inp.Confirm()) StartRun();
                    break;
                case RunState.Running:
                    Tick();
                    break;
                case RunState.Won:
                    if (Inp.Confirm()) { level++; BuildLevel(); SetState(RunState.Ready); ShowReady(); }
                    break;
                case RunState.Lost:
                    if (Inp.AnyPress()) { score = scoreAtLevelStart; BuildLevel(); StartRun(); }
                    break;
            }
            UpdateVignette();
        }

        void Tick()
        {
            float dt = Time.deltaTime;
            graceT = Mathf.Max(0, graceT - dt);
            timeLeft -= dt;
            if (timeLeft <= 0f) { timeLeft = 0f; RefreshHUD(); Lose("TIME'S UP!", "The vault locked down."); return; }

            // ---- move
            Vector2 m = Inp.Move();
            Vector3 dir = new Vector3(m.x, 0, m.y);
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            if (dir.sqrMagnitude > 0.01f) faceDir = dir.normalized;

            dashCd = Mathf.Max(0, dashCd - dt);
            if (Inp.Dash() && dashCd <= 0f)
            {
                dashDir = faceDir; dashT = DASH_TIME; dashCd = DASH_COOLDOWN;
                Play(cDash);
                Pop(player.position + Vector3.up * 0.3f, Pal.Player, 6);
            }
            Vector3 vel = dir * MOVE_SPEED;
            if (dashT > 0f) { dashT -= dt; vel = dashDir * DASH_SPEED; }
            cc.Move(vel * dt);

            Quaternion want = Quaternion.LookRotation(faceDir, Vector3.up);
            player.GetChild(0).rotation = Quaternion.Slerp(player.GetChild(0).rotation, want, 18f * dt);

            // ---- shards
            for (int i = shards.Count - 1; i >= 0; i--)
            {
                Vector3 d = shards[i].position - player.position; d.y = 0;
                if (d.magnitude < 0.95f)
                {
                    Pop(shards[i].position, Pal.Shard, 12);
                    Destroy(shards[i].gameObject);
                    shards.RemoveAt(i);
                    shardsGot++; score += 100; timeLeft += SHARD_TIME_BONUS;
                    Play(cPick);
                }
            }

            // ---- exit
            Vector3 gd = goalPos - player.position; gd.y = 0;
            if (gd.magnitude < 1.3f) { Win(); return; }

            // ---- alert ticking
            float maxMeter = 0f;
            foreach (var g in guards) maxMeter = Mathf.Max(maxMeter, g.meter);
            if (maxMeter > 0.05f)
            {
                tickT -= dt;
                if (tickT <= 0f) { Play(cTick, 0.5f + maxMeter * 0.5f); tickT = Mathf.Lerp(0.35f, 0.08f, maxMeter); }
            }
            RefreshHUD();
        }

        void Pop(Vector3 pos, Color col, int n)
        {
            var mat = Unlit(col);
            for (int i = 0; i < n; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(d.GetComponent<Collider>());
                d.GetComponent<Renderer>().sharedMaterial = mat;
                d.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.transform.position = pos;
                d.transform.localScale = Vector3.one * Random.Range(0.1f, 0.24f);
                var db = d.AddComponent<Debris>();
                db.vel = new Vector3(Random.Range(-4f, 4f), Random.Range(2f, 7f), Random.Range(-4f, 4f));
                db.life = Random.Range(0.45f, 0.9f);
            }
        }

        // ============================================================ camera
        void LateUpdate()
        {
            if (cam == null) return;
            float vf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float hf = vf * cam.aspect;
            float d = Mathf.Max(H * 0.60f / vf, W * 0.60f / hf);
            Quaternion rot = Quaternion.Euler(60f, 0f, 0f);
            Vector3 pos = new Vector3(0, 0.4f, -0.2f) - (rot * Vector3.forward) * d;
            if (shake > 0f)
            {
                shake = Mathf.Max(0f, shake - Time.deltaTime * 1.4f);
                pos += Random.insideUnitSphere * shake * 0.6f;
            }
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        // ============================================================ UI
        void SetupUI()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Liberation Sans", "Roboto", "Segoe UI" }, 64);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var cgo = new GameObject("HUD", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var sc = cgo.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            var t = cgo.transform;

            vignette = MakeImage(t, "Vignette", Pal.Alarm, true);
            vignette.color = new Color(Pal.Alarm.r, Pal.Alarm.g, Pal.Alarm.b, 0f);

            timerTx = MakeText(t, "Timer", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(0.5f, 0.5f), 72, TextAnchor.MiddleCenter, Pal.Text);
            levelTx = MakeText(t, "Level", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40, -30), new Vector2(0f, 1f), 40, TextAnchor.UpperLeft, Pal.Text);
            shardTx = MakeText(t, "Shards", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40, -30), new Vector2(1f, 1f), 40, TextAnchor.UpperRight, Pal.Shard);
            dashTx = MakeText(t, "Dash", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(0.5f, 0.5f), 34, TextAnchor.MiddleCenter, Pal.Text);

            ovPanel = MakeImage(t, "Overlay", new Color(0.02f, 0.03f, 0.08f, 0.78f), true);
            var ot = ovPanel.transform;
            ovTitle = MakeText(ot, "Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 130), new Vector2(0.5f, 0.5f), 120, TextAnchor.MiddleCenter, Pal.Text);
            ovSub = MakeText(ot, "Sub", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(0.5f, 0.5f), 40, TextAnchor.MiddleCenter, Pal.Text);
            ovHint = MakeText(ot, "Hint", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(0.5f, 0.5f), 44, TextAnchor.MiddleCenter, Pal.Shard);
        }

        Image MakeImage(Transform parent, string name, Color c, bool stretch)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = c; img.raycastTarget = false;
            var r = img.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            return img;
        }

        Text MakeText(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 pivot, int size, TextAnchor al, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.alignment = al; t.color = c; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.fontStyle = FontStyle.Bold;
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.7f); o.effectDistance = new Vector2(3, -3);
            var r = t.rectTransform;
            r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = new Vector2(1400, 160);
            return t;
        }

        void RefreshHUD()
        {
            int tl = Mathf.CeilToInt(timeLeft);
            timerTx.text = string.Format("TIME  {0:00}:{1:00}", tl / 60, tl % 60);
            timerTx.color = timeLeft < 10f && State == RunState.Running
                ? Color.Lerp(Pal.Text, Pal.Alarm, 0.5f + 0.5f * Mathf.Sin(Time.time * 10f)) : Pal.Text;
            levelTx.text = "LEVEL " + level + "\nSCORE " + score;
            shardTx.text = "SHARDS " + shardsGot + " / " + shardsTotal;
            dashTx.text = dashCd <= 0f ? "DASH READY  [SPACE]" : "DASH " + Mathf.RoundToInt((1f - dashCd / DASH_COOLDOWN) * 100f) + "%";
            dashTx.color = dashCd <= 0f ? Pal.Goal : new Color(Pal.Text.r, Pal.Text.g, Pal.Text.b, 0.5f);
        }

        void UpdateVignette()
        {
            float m = 0f;
            if (State == RunState.Running) foreach (var g in guards) m = Mathf.Max(m, g.meter);
            float a = m * 0.5f * (0.75f + 0.25f * Mathf.Sin(Time.time * 14f));
            vignette.color = new Color(Pal.Alarm.r, Pal.Alarm.g, Pal.Alarm.b, a);
        }

        void ShowOverlay(string title, string sub, string hint, Color titleCol, bool on)
        {
            ovPanel.gameObject.SetActive(on);
            ovTitle.text = title; ovTitle.color = titleCol;
            ovSub.text = sub; ovHint.text = hint;
        }

        void HideOverlay() { ovPanel.gameObject.SetActive(false); }

        void ShowReady()
        {
            ShowOverlay("", "", "Press SPACE to start", Pal.Player, true);
            RefreshHUD();
        }
    }
}
