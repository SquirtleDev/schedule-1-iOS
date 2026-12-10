using UnityEngine;

namespace Nightshift.UnityYard
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class YardPlayer : MonoBehaviour
    {
        [SerializeField] private Camera eye;
        [SerializeField] private float walkSpeed = 3.8f;
        [SerializeField] private float runSpeed = 5.7f;
        [SerializeField] private float reach = 3.0f;

        private readonly YardInventory inventory = new YardInventory(4);
        private CharacterController body;
        private YardObject target;
        private float verticalSpeed;
        private float pitch;
        private bool bag, menu, running, delivered, jumpRequested;
        private int moveFinger = -1;
        private int lookFinger = -1;
        private Vector2 stickOrigin;
        private Vector2 move;
        private float sensitivity = 0.13f;
        private string notice = "Find a filter and a power cell, then take both to the dispatch locker.";
        private GUIStyle panelStyle, thinStyle, buttonStyle;

        public void Configure(Camera playerCamera)
        {
            eye = playerCamera;
        }

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            if (eye == null) eye = GetComponentInChildren<Camera>();
            if (eye == null)
            {
                Debug.LogError("The yard player has no camera.", this);
                enabled = false;
                return;
            }
            sensitivity = PlayerPrefs.GetFloat("yard.lookSensitivity", 0.13f);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetInput();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetInput();
        }

        private void ResetInput()
        {
            moveFinger = -1;
            lookFinger = -1;
            move = Vector2.zero;
        }

        private void Update()
        {
            DrawnLayout layout = new DrawnLayout(Screen.safeArea);
            Vector2 look = ReadTouch(layout);
            Vector2 direction = move;
            bool jump = jumpRequested;
            jumpRequested = false;
#if UNITY_EDITOR || UNITY_STANDALONE
            if (Input.GetKeyDown(KeyCode.Tab)) bag = !bag;
            if (Input.GetKeyDown(KeyCode.Escape)) menu = !menu;
            if (!bag && !menu)
            {
                direction += new Vector2(Key(KeyCode.D) - Key(KeyCode.A), Key(KeyCode.W) - Key(KeyCode.S));
                if (Input.GetMouseButton(1))
                    look += new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10;
                jump |= Input.GetKeyDown(KeyCode.Space);
                if (Input.GetKeyDown(KeyCode.F)) Interact();
            }
#endif
            if (bag || menu)
            {
                ResetInput();
                return;
            }

            transform.Rotate(Vector3.up, look.x * sensitivity, Space.World);
            pitch = Mathf.Clamp(pitch - look.y * sensitivity, -78, 78);
            eye.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            direction = Vector2.ClampMagnitude(direction, 1);
            Vector3 horizontal = transform.right * direction.x + transform.forward * direction.y;
            if (body.isGrounded && verticalSpeed < 0) verticalSpeed = -2;
            if (body.isGrounded && jump) verticalSpeed = 4.5f;
            verticalSpeed += Physics.gravity.y * Time.deltaTime;
            body.Move((horizontal * (running || Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed)
                + Vector3.up * verticalSpeed) * Time.deltaTime);

            UpdateTarget();
        }

        private static int Key(KeyCode key) => Input.GetKey(key) ? 1 : 0;

        private Vector2 ReadTouch(DrawnLayout layout)
        {
            Vector2 looking = Vector2.zero;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                Vector2 cursor = new Vector2(touch.position.x, Screen.height - touch.position.y);
                if (touch.phase == TouchPhase.Began)
                {
                    if (menu || bag) continue;
                    if (layout.Use.Contains(cursor)) { Interact(); continue; }
                    if (layout.Bag.Contains(cursor)) { bag = true; continue; }
                    if (layout.Pause.Contains(cursor)) { menu = true; continue; }
                    if (layout.Run.Contains(cursor)) { running = !running; continue; }
                    if (layout.Jump.Contains(cursor)) { jumpRequested = true; continue; }
                    if (cursor.x < layout.Middle && moveFinger == -1 && layout.Safe.Contains(cursor))
                    {
                        moveFinger = touch.fingerId;
                        stickOrigin = touch.position;
                    }
                    else if (cursor.x >= layout.Middle && lookFinger == -1 && layout.Safe.Contains(cursor))
                    {
                        lookFinger = touch.fingerId;
                    }
                }

                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    if (touch.fingerId == moveFinger) { moveFinger = -1; move = Vector2.zero; }
                    if (touch.fingerId == lookFinger) lookFinger = -1;
                }
                else if (touch.fingerId == moveFinger)
                    move = Vector2.ClampMagnitude((touch.position - stickOrigin) / (layout.Scale * 57), 1);
                else if (touch.fingerId == lookFinger && touch.phase == TouchPhase.Moved)
                    looking += touch.deltaPosition / layout.Scale;
            }
            return looking;
        }

        private void UpdateTarget()
        {
            Ray ray = eye.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            target = Physics.Raycast(ray, out RaycastHit hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.collider.GetComponentInParent<YardObject>() : null;
        }

        private void Interact()
        {
            UpdateTarget();
            if (target != null) target.Use(inventory, ref delivered, out notice);
            else notice = "Aim at a supply or the dispatch locker and get closer.";
        }

        private void OnGUI()
        {
            DrawnLayout layout = new DrawnLayout(Screen.safeArea);
            int font = Mathf.RoundToInt(15 * layout.Scale);
            if (panelStyle == null)
            {
                panelStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                thinStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                buttonStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter };
            }
            panelStyle.fontSize = thinStyle.fontSize = buttonStyle.fontSize = font;
            if (menu || bag)
            {
                float width = Mathf.Min(layout.Safe.width - 24, 360 * layout.Scale);
                Rect section = new Rect(layout.Safe.center.x - width / 2, layout.Safe.center.y - 90 * layout.Scale, width, 180 * layout.Scale);
                GUILayout.BeginArea(section, GUI.skin.box);
                GUILayout.Label(menu ? "Settings" : "Inventory", thinStyle);
                if (menu)
                {
                    GUILayout.Label("Look sensitivity", thinStyle);
                    float updated = GUILayout.HorizontalSlider(sensitivity, 0.05f, 0.30f);
                    if (!Mathf.Approximately(updated, sensitivity))
                    {
                        sensitivity = updated;
                        PlayerPrefs.SetFloat("yard.lookSensitivity", sensitivity);
                    }
                }
                else
                {
                    GUILayout.Label("Filters: " + inventory.Quantity(Supply.Filter), thinStyle);
                    GUILayout.Label("Power cells: " + inventory.Quantity(Supply.Cell), thinStyle);
                    GUILayout.Label(inventory.Count + " / " + inventory.Capacity + " items", thinStyle);
                }
                if (GUILayout.Button("Resume", buttonStyle, GUILayout.Height(35 * layout.Scale))) { menu = false; bag = false; }
                GUILayout.EndArea();
                return;
            }

            float noticeWidth = Mathf.Min(layout.Safe.width - 20, 390 * layout.Scale);
            GUI.Box(new Rect(layout.Safe.center.x - noticeWidth / 2, layout.Safe.y + 8, noticeWidth, 54 * layout.Scale), notice, panelStyle);
            GUI.Label(new Rect(Screen.width / 2f - 10, Screen.height / 2f - 10, 20, 20), "+", thinStyle);
            GUI.Box(layout.Move, "MOVE", panelStyle);
            GUI.Box(layout.Use, target == null ? "Use" : target.Prompt, panelStyle);
            GUI.Box(layout.Jump, "Jump", panelStyle);
            GUI.Box(layout.Bag, "Bag", panelStyle);
            GUI.Box(layout.Pause, "Pause", panelStyle);
            GUI.Box(layout.Run, running ? "Walk" : "Run", panelStyle);
        }

        private readonly struct DrawnLayout
        {
            public readonly Rect Safe, Use, Bag, Pause, Run, Move, Jump;
            public readonly float Scale, Middle;

            public DrawnLayout(Rect safeArea)
            {
                Safe = new Rect(safeArea.x, Screen.height - safeArea.yMax, safeArea.width, safeArea.height);
                Scale = Mathf.Max(0.6f, Safe.height / 440f);
                Middle = Safe.center.x;
                float y = Safe.yMax - (58 * Scale);
                float x = Safe.xMax - (126 * Scale);
                Use = new Rect(x - 25 * Scale, y - 57 * Scale, 141 * Scale, 48 * Scale);
                Jump = new Rect(x - 133 * Scale, y, 58 * Scale, 45 * Scale);
                Bag = new Rect(x - 68 * Scale, y, 61 * Scale, 45 * Scale);
                Run = new Rect(x - 1 * Scale, y, 55 * Scale, 45 * Scale);
                Pause = new Rect(x + 60 * Scale, y, 56 * Scale, 45 * Scale);
                Move = new Rect(Safe.x + 10 * Scale, Safe.yMax - 101 * Scale, 91 * Scale, 91 * Scale);
            }
        }
    }
}
