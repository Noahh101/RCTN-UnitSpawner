using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace RCTNUnitSpawner
{
    /// <summary>
    /// In-game unit spawner for "Right Click to Necromance".
    /// F1 toggles a menu listing every unit type found in the game's Resources
    /// and lets you spawn them (singly or in batches) straight into the player's army.
    /// </summary>
    [BepInPlugin("com.natal.rctn.unitspawner", "RCTN Unit Spawner", "1.0.0")]
    public class UnitSpawnerPlugin : BaseUnityPlugin
    {
        private class UnitEntry
        {
            public string Name;
            public string Source;
            public string Kind;
            public float Health;
            public GameObject Template;
        }

        private ConfigEntry<KeyCode> toggleKey;
        private ConfigEntry<int> maxBatch;
        private ConfigEntry<float> spawnRadius;

        private readonly List<UnitEntry> catalog = new List<UnitEntry>();
        private readonly Dictionary<string, UnitEntry> byName = new Dictionary<string, UnitEntry>(StringComparer.OrdinalIgnoreCase);

        private bool showMenu;
        private bool savedCursorVisible;
        private Rect windowRect = new Rect(20f, 20f, 700f, 820f);
        private Vector2 scroll = Vector2.zero;
        private UnitEntry selected;
        private string customAmount = "10";
        private int batchAmount = 10;
        private string status = "Press a unit, then Spawn.";
        private GUISkin menuSkin;

        private static PropertyInfo animProp;

        private void Awake()
        {
            toggleKey = Config.Bind<KeyCode>("General", "ToggleKey", KeyCode.F1, "Key that opens/closes the spawner menu.");
            maxBatch = Config.Bind<int>("General", "MaxBatch", 200, "Largest number of units allowed in one batch.");
            spawnRadius = Config.Bind<float>("General", "SpawnRadius", 80f, "Base radius (world units) around the army leader in which units appear.");
            Logger.LogInfo("RCTN Unit Spawner loaded (toggle key: " + toggleKey.Value + ")");
        }

        private void Start()
        {
            BuildCatalog();
        }

        // ------------------------------------------------------------------ catalog

        private static string CleanName(string n)
        {
            if (n == null) return "";
            n = n.Replace("(Clone)", "");
            n = Regex.Replace(n, @"\s*\(\d+\)\s*$", "");
            return n.Trim();
        }

        private void AddEntry(GameObject template, string name, string source)
        {
            if (template == null || string.IsNullOrEmpty(name)) return;
            UnitEntry existing;
            if (byName.TryGetValue(name, out existing))
            {
                if (char.IsUpper(name[0]) && !char.IsUpper(existing.Name[0]))
                    existing.Name = name;
                return;
            }
            Flockie fl = template.GetComponent<Flockie>();
            if (fl == null) return;
            UnitEntry e = new UnitEntry();
            e.Name = name;
            e.Source = source;
            e.Kind = fl.GetType().Name;
            e.Health = fl.health;
            e.Template = template;
            byName[name] = e;
            catalog.Add(e);
        }

        private void BuildCatalog()
        {
            catalog.Clear();
            byName.Clear();

            // 1) single-unit prefabs in Resources/enemies
            try
            {
                UnityEngine.Object[] objs = Resources.LoadAll("enemies", typeof(GameObject));
                for (int i = 0; i < objs.Length; i++)
                {
                    GameObject go = objs[i] as GameObject;
                    if (go == null) continue;
                    Flockie[] fs = go.GetComponentsInChildren<Flockie>(true);
                    if (fs.Length == 0) continue;
                    AddEntry(fs[0].gameObject, CleanName(go.name), "enemies/" + go.name);
                }
            }
            catch (Exception ex) { Logger.LogWarning("Catalog (enemies) failed: " + ex.Message); }

            // 2) every Flockie child inside the enemy flock prefabs
            try
            {
                UnityEngine.Object[] objs = Resources.LoadAll("flocks", typeof(GameObject));
                for (int i = 0; i < objs.Length; i++)
                {
                    GameObject go = objs[i] as GameObject;
                    if (go == null) continue;
                    Flockie[] fs = go.GetComponentsInChildren<Flockie>(true);
                    for (int j = 0; j < fs.Length; j++)
                        AddEntry(fs[j].gameObject, CleanName(fs[j].gameObject.name), "flocks/" + go.name);
                }
            }
            catch (Exception ex) { Logger.LogWarning("Catalog (flocks) failed: " + ex.Message); }

            // 3) anything currently in the player's army that we haven't seen
            try
            {
                MyFlock mf = MyFlock.instance;
                if (mf != null && mf.flockies != null)
                {
                    for (int i = 0; i < mf.flockies.Count; i++)
                    {
                        Flockie f = mf.flockies[i];
                        if (f == null) continue;
                        AddEntry(f.gameObject, CleanName(f.gameObject.name), "current army");
                    }
                }
            }
            catch (Exception ex) { Logger.LogWarning("Catalog (army) failed: " + ex.Message); }

            catalog.Sort(delegate(UnitEntry a, UnitEntry b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });

            if (selected != null && !byName.ContainsKey(selected.Name)) selected = null;
            if (selected == null && catalog.Count > 0) selected = catalog[0];

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < catalog.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(catalog[i].Name);
            }
            Logger.LogInfo("Catalog: " + catalog.Count + " unit types: " + sb.ToString());
        }

        // ------------------------------------------------------------------ input / UI

        private bool InGameplay()
        {
            return GameMaster.ingame && MyFlock.instance != null && MyFlock.instance.transform.parent != null;
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey.Value))
            {
                showMenu = !showMenu;
                if (showMenu)
                {
                    savedCursorVisible = Cursor.visible;
                    Cursor.visible = true;
                    if (catalog.Count == 0 || InGameplay()) BuildCatalog();
                }
                else
                {
                    Cursor.visible = savedCursorVisible;
                }
            }
        }

        private void EnsureMenuSkin()
        {
            if (menuSkin != null) return;
            menuSkin = UnityEngine.Object.Instantiate(GUI.skin);
            menuSkin.label.fontSize = 20;
            menuSkin.button.fontSize = 20;
            menuSkin.button.padding = new RectOffset(10, 10, 6, 6);
            menuSkin.textField.fontSize = 20;
            menuSkin.textField.padding = new RectOffset(8, 8, 6, 6);
            menuSkin.window.fontSize = 22;
            menuSkin.window.padding.top = 34;
        }

        private void OnGUI()
        {
            if (!showMenu) return;
            EnsureMenuSkin();
            GUISkin prevSkin = GUI.skin;
            GUI.skin = menuSkin;
            try
            {
                windowRect = GUILayout.Window(0x52435450, windowRect, DrawWindow, "RCTN Unit Spawner  (" + toggleKey.Value + " to close)");
            }
            finally
            {
                GUI.skin = prevSkin;
            }
        }

        private void DrawWindow(int id)
        {
            bool ingame = InGameplay();
            MyFlock mf = MyFlock.instance;

            if (ingame)
            {
                int count = (mf.flockies != null) ? mf.flockies.Count : 0;
                GUILayout.Label("Army: " + count + " units  (necromancy cap " + mf.numMax + ")");
            }
            else
            {
                GUILayout.Label("Not in a run - start a game to spawn units.");
            }

            GUILayout.Label("Unit types (" + catalog.Count + "):");
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < catalog.Count; i++)
            {
                UnitEntry e = catalog[i];
                string label = ((e == selected) ? "> " : "   ") + e.Name + "   [" + e.Kind + ", HP " + e.Health + ", " + e.Source + "]";
                if (GUILayout.Button(label, GUILayout.ExpandWidth(true)))
                    selected = e;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(8f);
            GUILayout.Label("Selected: " + (selected != null ? selected.Name : "(none)"));

            GUILayout.BeginHorizontal();
            GUILayout.Label("Batch size:", GUILayout.ExpandWidth(false));
            int[] presets = new int[] { 1, 5, 10, 25, 50 };
            for (int i = 0; i < presets.Length; i++)
            {
                if (GUILayout.Button(presets[i].ToString()))
                {
                    batchAmount = presets[i];
                    customAmount = batchAmount.ToString();
                }
            }
            string typed = GUILayout.TextField(customAmount, 5, GUILayout.Width(90f));
            if (typed != customAmount)
            {
                customAmount = typed;
                int parsed;
                if (int.TryParse(customAmount, out parsed)) batchAmount = parsed;
            }
            GUILayout.EndHorizontal();
            batchAmount = Mathf.Clamp(batchAmount, 1, Mathf.Max(1, maxBatch.Value));

            bool canSpawn = ingame && selected != null;
            GUI.enabled = canSpawn;
            if (GUILayout.Button("Spawn 1 " + (selected != null ? selected.Name : "")))
                SpawnAndReport(selected, 1);
            if (GUILayout.Button("Spawn batch: " + batchAmount + " x " + (selected != null ? selected.Name : "")))
                SpawnAndReport(selected, batchAmount);
            GUI.enabled = ingame && catalog.Count > 0;
            if (GUILayout.Button("Spawn 1 of EVERY type (" + catalog.Count + ")"))
                SpawnOfEveryType();
            GUI.enabled = true;
            if (GUILayout.Button("Refresh unit list"))
            {
                BuildCatalog();
                status = "Refreshed: " + catalog.Count + " unit types.";
            }

            GUILayout.Space(8f);
            GUILayout.Label(status);
            GUI.DragWindow();
        }

        // ------------------------------------------------------------------ spawning

        private void SpawnAndReport(UnitEntry e, int count)
        {
            if (e == null) return;
            int n = Spawn(e, count);
            if (n > 0) status = "Spawned " + n + " x " + e.Name + ".";
            Logger.LogInfo(status);
        }

        private void SpawnOfEveryType()
        {
            int total = 0;
            for (int i = 0; i < catalog.Count; i++) total += Spawn(catalog[i], 1);
            if (total > 0) status = "Spawned " + total + " units (one of each type).";
            Logger.LogInfo(status);
        }

        private static tk2dSpriteAnimator GetAnim(Flockie fl)
        {
            try
            {
                if (animProp == null)
                    animProp = typeof(Base).GetProperty("anim", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (animProp != null)
                {
                    tk2dSpriteAnimator a = animProp.GetValue(fl, null) as tk2dSpriteAnimator;
                    if (a != null) return a;
                }
            }
            catch (Exception) { }
            return fl.GetComponentInChildren<tk2dSpriteAnimator>();
        }

        private int Spawn(UnitEntry e, int count)
        {
            MyFlock mf = MyFlock.instance;
            if (mf == null || mf.flockies == null) { status = "Start a game first."; return 0; }
            Transform armyRoot = mf.transform.parent;
            if (armyRoot == null) { status = "Army root not found."; return 0; }
            if (e == null || e.Template == null) { status = "Unit template is gone - press Refresh."; return 0; }

            Vector3 c = mf.transform.position;
            float r = spawnRadius.Value + 10f * Mathf.Sqrt((float)count);
            int made = 0;

            for (int i = 0; i < count; i++)
            {
                try
                {
                    GameObject go = (GameObject)UnityEngine.Object.Instantiate(e.Template);
                    Flockie[] fs = go.GetComponentsInChildren<Flockie>(true);
                    if (fs.Length == 0) { UnityEngine.Object.Destroy(go); continue; }
                    Flockie fl = fs[0];
                    Transform t = fl.transform;

                    // Parent under the army root immediately (before Start runs),
                    // so Flockie.Start() finds MyFlock and registers the unit itself.
                    t.parent = armyRoot;
                    if (t.gameObject != go) UnityEngine.Object.Destroy(go);

                    t.gameObject.name = e.Name;
                    if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);

                    Vector2 off = UnityEngine.Random.insideUnitCircle * r;
                    t.position = new Vector3(c.x + off.x, c.y + off.y, t.position.z);
                    Vector3 lp = t.localPosition;
                    lp.z = 0f;
                    t.localPosition = lp;

                    if (fl.allyLibrary != null)
                    {
                        tk2dSpriteAnimator an = GetAnim(fl);
                        if (an != null) an.Library = fl.allyLibrary;
                    }
                    fl.accel += 2f;
                    fl.myFlock = mf;
                    t.gameObject.SendMessage("OnInstantiate", SendMessageOptions.DontRequireReceiver);
                    made++;
                }
                catch (Exception ex)
                {
                    Logger.LogError("Spawn failed for " + e.Name + ": " + ex);
                    status = "Spawn error (see LogOutput.log): " + ex.Message;
                    break;
                }
            }

            if (made > 0) StartCoroutine(RefreshHud());
            return made;
        }

        private IEnumerator RefreshHud()
        {
            yield return null;
            yield return null;
            try
            {
                if (FPI.inst != null) FPI.inst.UpdatePercent();
            }
            catch (Exception ex)
            {
                Logger.LogWarning("HUD refresh failed: " + ex.Message);
            }
        }
    }
}
