using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoinCircuit
{
    // The scene is intentionally built from primitives, so no external assets are required.
    public sealed class RollGame : MonoBehaviour
    {
        public const int CoinCount = 20;
        public const float Duration = 60f;
        public static RollGame Instance { get; private set; }
        public bool Playing => started && !finished && !paused;
        public int Score => CalculateScore(collected, hits, remaining, won);
        public static int CalculateScore(int coins, int collisions, float seconds, bool cleared)
            => Mathf.Max(0, coins * 100 - collisions * 50 + (cleared ? Mathf.CeilToInt(seconds) * 20 : 0));
        public Rigidbody Ball { get; private set; }
        bool started, finished, paused, won;
        int collected, hits, best, rank;
        float remaining = Duration, hitCooldown, flash;
        Vector3 spawn = new Vector3(0, .65f, -10);
        Material floorMat, wallMat, hazardMat, coinMat, ballMat;
        AudioSource speaker;
        AudioClip coinTone, hitTone, finishTone;
        GUIStyle small, label, title, big, button;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1;
            best = PlayerPrefs.GetInt("CoinCircuit.Best", 0);
            floorMat = Mat(new Color(.055f, .095f, .16f), .2f);
            wallMat = Mat(new Color(.16f, .32f, .45f), .4f);
            hazardMat = Mat(new Color(1f, .22f, .28f), .3f);
            coinMat = Mat(new Color(1f, .72f, .15f), .65f);
            ballMat = Mat(new Color(.22f, .92f, .9f), .65f);
            speaker = gameObject.AddComponent<AudioSource>();
            coinTone = Tone(880, .12f); hitTone = Tone(130, .18f); finishTone = Tone(1100, .4f);
            CreateArena();
        }

        static Material Mat(Color c, float smooth)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = c; m.SetFloat("_Glossiness", smooth); return m;
        }
        GameObject Shape(string name, PrimitiveType type, Vector3 at, Vector3 scale, Material material)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name; g.transform.SetParent(transform);
            g.transform.position = at; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = material; return g;
        }
        void CreateArena()
        {
            RenderSettings.ambientLight = new Color(.5f, .58f, .7f);
            RenderSettings.fog = false;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.transform.SetParent(transform);
            sun.type = LightType.Directional; sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(48, -30, 0); sun.shadows = LightShadows.Soft;
            Shape("Arena", PrimitiveType.Cube, new Vector3(0, -.4f, 0), new Vector3(26, .8f, 26), floorMat);
            Shape("North boundary", PrimitiveType.Cube, new Vector3(0, .5f, 13), new Vector3(27, 1, .5f), wallMat);
            Shape("South boundary", PrimitiveType.Cube, new Vector3(0, .5f, -13), new Vector3(27, 1, .5f), wallMat);
            Shape("West boundary", PrimitiveType.Cube, new Vector3(-13, .5f, 0), new Vector3(.5f, 1, 26), wallMat);
            Shape("East boundary", PrimitiveType.Cube, new Vector3(13, .5f, 0), new Vector3(.5f, 1, 26), wallMat);
            var grid = Mat(new Color(.1f, .17f, .25f), 0);
            for (int i = -12; i <= 12; i += 2)
            {
                var a = Shape("Grid", PrimitiveType.Cube, new Vector3(i, .006f, 0), new Vector3(.025f, .01f, 25), grid);
                var b = Shape("Grid", PrimitiveType.Cube, new Vector3(0, .006f, i), new Vector3(25, .01f, .025f), grid);
                Destroy(a.GetComponent<Collider>()); Destroy(b.GetComponent<Collider>());
            }
            var ball = Shape("Player", PrimitiveType.Sphere, spawn, Vector3.one * 1.2f, ballMat);
            Ball = ball.AddComponent<Rigidbody>(); Ball.mass = 1; Ball.linearDamping = 1.4f;
            Ball.angularDamping = .3f; Ball.interpolation = RigidbodyInterpolation.Interpolate;
            Ball.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ball.AddComponent<BallController>();
            var physics = new PhysicsMaterial("Ball grip") { dynamicFriction = .45f, staticFriction = .45f, bounciness = .15f };
            ball.GetComponent<Collider>().material = physics;
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.gameObject.tag = "MainCamera"; cam.transform.SetParent(transform);
            cam.backgroundColor = new Color(.02f, .035f, .06f); cam.clearFlags = CameraClearFlags.SolidColor;
            cam.orthographic = true; cam.orthographicSize = 19; cam.farClipPlane = 150;
            cam.transform.position = new Vector3(0, 29, -21); cam.transform.LookAt(Vector3.zero);
            cam.gameObject.AddComponent<AudioListener>();
            cam.gameObject.AddComponent<ArenaCamera>();
            Vector2[] coins = {
                new Vector2(-10,-10), new Vector2(-5,-10), new Vector2(5,-10), new Vector2(10,-10),
                new Vector2(-10,-5), new Vector2(-5,-5), new Vector2(0,-5), new Vector2(5,-5), new Vector2(10,-5),
                new Vector2(-10,0), new Vector2(10,0),
                new Vector2(-10,5), new Vector2(-5,5), new Vector2(0,5), new Vector2(5,5), new Vector2(10,5),
                new Vector2(-10,10), new Vector2(-5,10), new Vector2(5,10), new Vector2(10,10)
            };
            foreach (var p in coins)
            {
                var coin = Shape("Coin", PrimitiveType.Cylinder, new Vector3(p.x, .95f, p.y), new Vector3(.8f, .13f, .8f), coinMat);
                coin.transform.rotation = Quaternion.Euler(90, 0, 0);
                coin.GetComponent<Collider>().isTrigger = true; coin.AddComponent<Coin>();
            }
            Hazard(new Vector3(-7.5f, .65f, -7.5f), new Vector3(4, 1.3f, .8f));
            Hazard(new Vector3(7.5f, .65f, 7.5f), new Vector3(4, 1.3f, .8f));
            Hazard(new Vector3(-7.5f, .65f, 7.5f), new Vector3(.8f, 1.3f, 4));
            Hazard(new Vector3(7.5f, .65f, -7.5f), new Vector3(.8f, 1.3f, 4));
            Moving(new Vector3(0, .7f, 0), new Vector3(5, 1.4f, .8f), Vector3.right, 5f, .85f);
            Moving(new Vector3(-3, .7f, 7.5f), new Vector3(1.2f, 1.4f, 1.2f), Vector3.right, 5f, 1.1f);
            Moving(new Vector3(3, .7f, -7.5f), new Vector3(1.2f, 1.4f, 1.2f), Vector3.right, 5f, 1.3f);
        }
        GameObject Hazard(Vector3 p, Vector3 size)
        {
            var g = Shape("Red obstacle", PrimitiveType.Cube, p, size, hazardMat); g.AddComponent<HazardMarker>(); return g;
        }
        void Moving(Vector3 p, Vector3 size, Vector3 axis, float distance, float speed)
        {
            var g = Hazard(p, size); var rb = g.AddComponent<Rigidbody>(); rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var mover = g.AddComponent<MovingObstacle>(); mover.origin = p; mover.axis = axis; mover.distance = distance; mover.speed = speed;
        }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.R)) { Restart(); return; }
            if (!started && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))) started = true;
            if (started && !finished && Input.GetKeyDown(KeyCode.Escape)) TogglePause();
            if (!Playing) return;
            remaining = Mathf.Max(0, remaining - Time.deltaTime);
            hitCooldown -= Time.deltaTime; flash = Mathf.Max(0, flash - Time.deltaTime);
            if (Ball.position.y < -3) { Ball.position = spawn; Ball.linearVelocity = Vector3.zero; Hit(); }
            if (remaining <= 0) End(false);
        }
        void OnApplicationFocus(bool focus) { if (!focus && Playing) TogglePause(); }
        public void Collect()
        {
            if (!Playing) return;
            collected++; speaker.PlayOneShot(coinTone, .3f);
            if (collected == CoinCount) End(true);
        }
        public void Hit()
        {
            if (!Playing || hitCooldown > 0) return;
            hits++; hitCooldown = 1f; flash = .35f; speaker.PlayOneShot(hitTone, .3f);
        }
        void End(bool clear)
        {
            won = clear; finished = true; Ball.linearVelocity = Vector3.zero; Ball.angularVelocity = Vector3.zero;
            speaker.PlayOneShot(finishTone, .25f);
            rank = 0;
            for (int i = 1; i <= 5; i++)
            {
                string key = "CoinCircuit.Rank." + i;
                if (!PlayerPrefs.HasKey(key) || Score > PlayerPrefs.GetInt(key))
                {
                    for (int j = 5; j > i; j--)
                        if (PlayerPrefs.HasKey("CoinCircuit.Rank." + (j - 1)))
                            PlayerPrefs.SetInt("CoinCircuit.Rank." + j, PlayerPrefs.GetInt("CoinCircuit.Rank." + (j - 1)));
                    PlayerPrefs.SetInt(key, Score); rank = i; break;
                }
            }
            best = Mathf.Max(best, Score); PlayerPrefs.SetInt("CoinCircuit.Best", best); PlayerPrefs.Save();
        }
        void TogglePause() { paused = !paused; Time.timeScale = paused ? 0 : 1; }
        void Restart() { Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
        static AudioClip Tone(float frequency, float duration)
        {
            int count = Mathf.CeilToInt(44100 * duration); float[] data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Sin(2 * Mathf.PI * frequency * i / 44100) * (1f - (float)i / count) * .35f;
            var clip = AudioClip.Create("Tone", count, 1, 44100, false); clip.SetData(data, 0); return clip;
        }
        void Styles()
        {
            if (title != null) return;
            small = Style(15, new Color(.65f, .75f, .85f)); label = Style(21, Color.white);
            title = Style(42, Color.white); title.fontStyle = FontStyle.Bold;
            big = Style(34, new Color(.3f, .96f, .9f)); big.fontStyle = FontStyle.Bold;
            button = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
        }
        static GUIStyle Style(int size, Color color)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = TextAnchor.MiddleLeft };
            s.normal.textColor = color; return s;
        }
        static void Panel(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
        void Text(float x, float y, float w, float h, string t, GUIStyle s) => GUI.Label(new Rect(x,y,w,h), t, s);
        void OnGUI()
        {
            Styles(); float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 800f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280 * scale) / 2, (Screen.height - 800 * scale) / 2), Quaternion.identity, Vector3.one * scale);
            Panel(new Rect(24, 20, 1232, 92), new Color(.025f, .045f, .08f, .96f));
            Text(44, 30, 300, 30, "COIN CIRCUIT", label); Text(44, 64, 310, 24, "ROLL / COLLECT / BEAT YOUR BEST", small);
            Text(380, 30, 180, 25, "COINS", small); Text(380, 55, 180, 45, $"{collected:00} / {CoinCount}", big);
            Text(590, 30, 160, 25, "TIME LEFT", small); Text(590, 55, 160, 45, $"{remaining:00.0}s", big);
            Text(795, 30, 150, 25, "HITS  (-50)", small); Text(795, 55, 130, 45, hits.ToString("00"), big);
            Text(990, 30, 240, 25, $"SCORE   /   BEST {best}", small); Text(990, 55, 240, 45, Score.ToString("0000"), big);
            Panel(new Rect(24, 748, 1232, 34), new Color(.025f, .045f, .08f, .94f));
            Text(42, 748, 1200, 34, "WASD / ARROWS  Move       SPACE  Brake       ESC  Pause       R  Retry           GOLD +100     RED -50", small);
            if (flash > 0) { Panel(new Rect(24, 115, 1232, 5), new Color(1, .2f, .25f)); }
            if (!started || paused || finished)
            {
                Panel(new Rect(300, 155, 680, 555), new Color(.025f, .045f, .08f, .98f));
                if (!started)
                {
                    Text(350, 185, 580, 60, "COIN CIRCUIT", title);
                    Text(350, 255, 580, 38, "20 coins. 60 seconds. One rolling ball.", label);
                    Text(350, 310, 580, 35, "Move with WASD or arrow keys.", label);
                    Text(350, 350, 580, 35, "Hold SPACE to brake near tight corners.", label);
                    Text(350, 390, 580, 35, "Avoid red blocks, including moving obstacles.", label);
                    Text(350, 450, 580, 32, "Coin +100   /   Hit -50   /   Clear bonus +20 per second", small);
                    Text(350, 487, 580, 32, "Collect every coin to earn the remaining-time bonus.", small);
                    if (GUI.Button(new Rect(350, 565, 580, 64), "START RUN  [ENTER]", button)) started = true;
                }
                else if (paused)
                {
                    Text(350, 200, 580, 70, "PAUSED", title);
                    Text(350, 290, 580, 45, "Take your time. The clock is stopped.", label);
                    if (GUI.Button(new Rect(350, 405, 580, 64), "RESUME  [ESC]", button)) TogglePause();
                    if (GUI.Button(new Rect(350, 490, 580, 64), "RETRY  [R]", button)) Restart();
                }
                else
                {
                    Text(350, 180, 580, 60, won ? "CIRCUIT CLEARED!" : "TIME'S UP", title);
                    Text(350, 245, 580, 50, $"{Score:0000} POINTS", big);
                    Text(350, 302, 580, 30, $"Coins {collected} x 100   -   Hits {hits} x 50   +   Bonus {(won ? Mathf.CeilToInt(remaining) * 20 : 0)}", small);
                    Text(350, 345, 580, 30, rank > 0 ? $"LOCAL TOP 5   /   YOUR RANK #{rank}" : "LOCAL TOP 5", label);
                    for (int i = 1; i <= 5; i++)
                        Text(370, 382 + (i - 1) * 30, 540, 30, $"0{i}                                      " + (PlayerPrefs.HasKey("CoinCircuit.Rank." + i) ? PlayerPrefs.GetInt("CoinCircuit.Rank." + i).ToString("0000") : "----"), small);
                    if (GUI.Button(new Rect(350, 570, 580, 64), "PLAY AGAIN  [R]", button)) Restart();
                }
            }
        }
        void OnDestroy()
        {
            Time.timeScale = 1;
            if (Instance == this) Instance = null;
        }
    }
    public sealed class BallController : MonoBehaviour
    {
        Rigidbody rb;
        void Awake() { rb = GetComponent<Rigidbody>(); }
        void FixedUpdate()
        {
            if (!RollGame.Instance.Playing) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; return; }
            float x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            float z = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
            rb.AddForce(Vector3.ClampMagnitude(new Vector3(x, 0, z), 1) * 23, ForceMode.Acceleration);
            var v = rb.linearVelocity; var flat = Vector3.ClampMagnitude(new Vector3(v.x, 0, v.z), 9);
            if (Input.GetKey(KeyCode.Space)) flat *= .85f;
            rb.linearVelocity = new Vector3(flat.x, v.y, flat.z);
        }
        void OnCollisionEnter(Collision c) { if (c.gameObject.GetComponent<HazardMarker>()) RollGame.Instance.Hit(); }
        void OnCollisionStay(Collision c) { if (c.gameObject.GetComponent<HazardMarker>()) RollGame.Instance.Hit(); }
    }
    public sealed class Coin : MonoBehaviour
    {
        float baseY; bool taken;
        void Start() { baseY = transform.position.y; }
        void Update()
        {
            if (!RollGame.Instance.Playing) return;
            transform.Rotate(Vector3.up, 110 * Time.deltaTime, Space.World);
            var p = transform.position; p.y = baseY + Mathf.Sin(Time.time * 3 + p.x) * .15f; transform.position = p;
        }
        void OnTriggerEnter(Collider other)
        {
            if (taken || !RollGame.Instance.Playing || !other.GetComponent<BallController>()) return;
            taken = true; RollGame.Instance.Collect(); Destroy(gameObject);
        }
    }
    public sealed class HazardMarker : MonoBehaviour { }
    public sealed class MovingObstacle : MonoBehaviour
    {
        public Vector3 origin, axis; public float distance, speed; float elapsed; Rigidbody rb;
        void Awake() { rb = GetComponent<Rigidbody>(); }
        void FixedUpdate()
        {
            if (!RollGame.Instance.Playing) return;
            elapsed += Time.fixedDeltaTime; rb.MovePosition(origin + axis * (Mathf.Sin(elapsed * speed) * distance));
        }
    }
    public sealed class ArenaCamera : MonoBehaviour
    {
        void LateUpdate()
        {
            // Keep the entire arena visible, also in narrow Game views.
            var cam = GetComponent<Camera>(); cam.orthographicSize = Mathf.Max(19, 19 / cam.aspect);
        }
    }
}
