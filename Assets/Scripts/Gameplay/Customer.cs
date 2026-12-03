using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace Fonda
{
    /// <summary>
    /// A customer at the bar (S3): walks from the door to its seat, orders (speech bubble and face), waits with
    /// running patience, eats once served and walks back out. Leaves angry if patience runs out (S4).
    /// The rules live in <see cref="CustomerCycle"/>; this component only moves and shows them.
    /// </summary>
    public class Customer : MonoBehaviour
    {
        [Header("Parts")]
        [SerializeField] Transform body;
        [SerializeField] Transform head;
        [SerializeField] Renderer bodyRenderer;
        [SerializeField] Renderer faceRenderer;
        [SerializeField] TextMeshPro bubble;
        [Tooltip("Row under the dish name in the bubble: the ordered ingredients as small models, and the extra one marked with a red cross.")]
        [SerializeField] Transform iconRow;
        [SerializeField] float iconSize = 0.11f;
        [SerializeField] float iconSpacing = 0.15f;
        [Tooltip("Blender characters in FondaCoreLoopBuilder.CustomerTypes order; the profile picks one, or one at random. Empty: the blockout parts above are used.")]
        [SerializeField] CustomerLook[] looks = Array.Empty<CustomerLook>();
        [Tooltip("The customer's body for physics: thrown ingredients and coins bump into it. Fitted to the look.")]
        [SerializeField] CapsuleCollider hitBox;
        [SerializeField, Min(0.05f)] float hitRadius = 0.22f;

        /// <summary>The collider thrown things hit; it follows the body and fits the look's height.</summary>
        public CapsuleCollider HitBox => hitBox;

        // Height of the hit box when there is no Blender look (the capsule fallback figure).
        const float FallbackHeight = 1.7f;

        [Header("Motion")]
        [SerializeField] float walkSpeed = 1.0f;
        [Tooltip("How much the body drops when sitting on the stool.")]
        [SerializeField] float sitDrop = 0.3f;
        [Tooltip("Height of the stool cushion; a Blender character sits with its thighs on it.")]
        [SerializeField] float seatHeight = 0.62f;
        [Tooltip("Gap between the top of the character and its speech bubble.")]
        [SerializeField] float bubbleGap = 0.18f;
        [SerializeField] float shakeSeconds = 0.6f;
        [SerializeField] float shakeDegrees = 25f;

        [Header("Look")]
        [SerializeField] Color happyColor = new Color(0.30f, 0.80f, 0.35f);
        [SerializeField] Color neutralColor = new Color(0.95f, 0.80f, 0.25f);
        [SerializeField] Color angryColor = new Color(0.90f, 0.25f, 0.20f);
        [SerializeField] Color[] bodyColors =
        {
            new Color(0.25f, 0.45f, 0.80f), new Color(0.75f, 0.35f, 0.55f), new Color(0.35f, 0.60f, 0.45f),
            new Color(0.85f, 0.55f, 0.25f), new Color(0.50f, 0.40f, 0.70f),
        };

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public event Action<Customer> Left;
        /// <summary>The customer took the plate.</summary>
        public event Action<Customer> Served;
        /// <summary>The player put something on the tray that was not ordered.</summary>
        public event Action<Customer> Refused;
        /// <summary>Patience ran out and the customer stood up without eating.</summary>
        public event Action<Customer> LeftAngry;
        /// <summary>
        /// The first squirt of sauce the customer received, with how it took it (the effects count once per customer;
        /// later squirts only get the reaction).
        /// </summary>
        public event Action<Customer, SauceReaction> Sauced;
        /// <summary>
        /// The first ingredient thrown at the customer, with how it took it. Like sauce, the effects count once per
        /// customer; later hits only get the reaction.
        /// </summary>
        public event Action<Customer, SauceReaction> FoodHit;

        public RecipeData Order { get; private set; }
        public BarSeat Seat { get; private set; }
        public CustomerCycle Cycle { get; private set; }
        /// <summary>The type of customer (customer types S1); null for a plain customer.</summary>
        public CustomerProfile Profile { get; private set; }
        /// <summary>Extra coins earned by the speed combo when served (combo S2).</summary>
        public int TipBonus { get; private set; }
        /// <summary>
        /// The tip is multiplied by this: sauce and thrown food please or annoy (1 when nothing landed on the customer).
        /// The first squirt and the first ingredient each count once, and their effects multiply.
        /// </summary>
        public float TipMultiplier { get; private set; } = 1f;
        /// <summary>True once a squirt of sauce has landed on the customer.</summary>
        public bool HasBeenSauced { get; private set; }
        /// <summary>True once a thrown ingredient has hit the customer.</summary>
        public bool HasBeenHitByFood { get; private set; }

        Vector3 door;
        Transform waitSpot;
        bool seated;
        bool released;
        CustomerLook look;
        float sitOffset;
        MaterialPropertyBlock block;
        Coroutine shake;

        /// <summary>
        /// Sets the customer on its way to a seat it has already claimed. With no seat (every one is taken) it goes to
        /// <paramref name="waitingSpot"/> and waits on foot, its patience not running, until <see cref="AssignSeat"/>.
        /// </summary>
        public void Init(RecipeData order, BarSeat seat, Vector3 doorPosition, float patienceSeconds, float eatSeconds,
            CustomerProfile profile = null, Transform waitingSpot = null)
        {
            Order = order;
            Profile = profile;
            Seat = seat;
            waitSpot = waitingSpot;
            door = doorPosition;
            Cycle = new CustomerCycle(patienceSeconds, eatSeconds);
            transform.position = doorPosition;
            PickLook();
            if (look == null && bodyRenderer != null && bodyColors.Length > 0)
                SetColor(bodyRenderer, bodyColors[UnityEngine.Random.Range(0, bodyColors.Length)]);
            ShowBubble(null);
            UpdateFace();
            Debug.Log("[Customer] Entra " + (profile != null ? profile.DisplayName : "un cliente") +
                      (seat != null ? " y va al asiento " + seat.name : " y espera de pie") + " (pide " + order.DisplayName + ")");
        }

        /// <summary>True while the customer waits on foot for a seat.</summary>
        public bool IsStandingByTheDoor => Seat == null && Cycle != null && Cycle.State == CustomerState.Arriving;

        /// <summary>A seat freed for the customer who was waiting on foot (the seat was already claimed for it).</summary>
        public void AssignSeat(BarSeat seat)
        {
            if (seat == null || Seat != null) return;
            Seat = seat;
            Debug.Log("[Customer] " + (Profile != null ? Profile.DisplayName : "El cliente") + " pasa a sentarse en " + seat.name);
        }

        /// <summary>Called by the seat when the tray matches the order. False if not waiting for it.</summary>
        public bool Serve()
        {
            if (Cycle == null || !Cycle.Serve()) return false;
            Debug.Log("[Customer] Recibe su plato: " + Order.DisplayName);
            thanksText = ThanksText;
            ShowBubble(thanksText);
            Served?.Invoke(this);
            return true;
        }

        const string ThanksText = "¡Gracias, doña!";

        /// <summary>The shift's speed combo after this delivery: shown in the bubble from x2, with its extra coins.</summary>
        public void ApplyCombo(int combo, int tipBonus)
        {
            TipBonus = Mathf.Max(0, tipBonus);
            thanksText = combo >= 2 ? ThanksText + "\n¡Combo ×" + combo + "!" : ThanksText;
            ShowBubble(thanksText);
        }

        /// <summary>The player put something that was not ordered on the tray.</summary>
        public void ShakeHead()
        {
            if (Cycle == null || Cycle.State != CustomerState.Waiting) return;
            Refused?.Invoke(this);
            if (head == null) return;
            if (shake != null) StopCoroutine(shake);
            shake = StartCoroutine(Shake());
        }

        // ---- Sauce and food: a squirt or a thrown ingredient that lands on the customer.

        const float ReactionSeconds = 2f;
        string thanksText;
        Coroutine reaction, hop, duck;

        /// <summary>
        /// A squirt of sauce landed on the customer sitting at the bar. It reacts by its type; the first squirt also
        /// changes its patience and tip and may break the combo (see <see cref="SauceRule"/>).
        /// </summary>
        public void ReceiveSauce()
        {
            if (!CanBeHit) return;
            var how = Profile != null ? Profile.SauceReaction : SauceReaction.Indifferent;
            bool first = !HasBeenSauced;
            HasBeenSauced = true;
            TakeHit(how, first, Profile != null ? Profile.SauceLine : null, Move.Shake, "salsa");
            if (first) Sauced?.Invoke(this, how);
        }

        /// <summary>
        /// An ingredient thrown at the customer sitting at the bar (see <see cref="Ingredient"/>). It reacts by its type,
        /// like with sauce: the first hit also changes its patience and tip and may break the combo.
        /// </summary>
        public void ReceiveFood()
        {
            if (!CanBeHit) return;
            var how = Profile != null ? Profile.FoodReaction : SauceReaction.Indifferent;
            bool first = !HasBeenHitByFood;
            HasBeenHitByFood = true;
            TakeHit(how, first, Profile != null ? Profile.FoodLine : null, Move.Duck, "comida");
            if (first) FoodHit?.Invoke(this, how);
        }

        /// <summary>Only a customer sitting at the bar, waiting or eating, takes sauce or food.</summary>
        bool CanBeHit => Cycle != null && Seat != null &&
                         (Cycle.State == CustomerState.Waiting || Cycle.State == CustomerState.Eating);

        /// <summary>
        /// Applies the <see cref="SauceRule"/> effects on the first hit of a kind, then reacts: a hop when the customer
        /// likes it, <paramref name="otherwise"/> when not.
        /// </summary>
        void TakeHit(SauceReaction how, bool first, string line, Move otherwise, string what)
        {
            if (first)
            {
                Cycle.AddPatience(SauceRule.PatienceChange(how, Cycle.MaxPatience));
                TipMultiplier *= SauceRule.TipMultiplier(how);
                UpdateFace();
                Debug.Log("[Customer] Le cae " + what + " a " + (Profile != null ? Profile.DisplayName : "un cliente") + ": " + how +
                          " (paciencia " + Cycle.Patience.ToString("0.0") + "/" + Cycle.MaxPatience.ToString("0.0") +
                          ", propina ×" + TipMultiplier.ToString("0.##") + ")");
            }
            React(line, how == SauceReaction.Likes ? Move.Hop : otherwise);
        }

        // ---- Coins: a tip thrown at the customer.

        static readonly string[] CoinLines = { "¡Oiga! ¡Cuidado!", "¡Qué falta de respeto!", "¡Eso no se hace!" };

        /// <summary>The customer was hit by a thrown coin (see <see cref="TipCoin"/>).</summary>
        public event Action<Customer> CoinThrown;

        /// <summary>
        /// A coin thrown at the customer: it ducks and is offended. Nothing else happens: the coin is lost and gives
        /// nothing in return, so throwing a tip stays a gesture and not a trick.
        /// </summary>
        public void ReceiveCoin()
        {
            if (Cycle == null) return;
            Debug.Log("[Customer] Le tiran una moneda a " + (Profile != null ? Profile.DisplayName : "un cliente"));
            React(CoinLines[UnityEngine.Random.Range(0, CoinLines.Length)], Move.Duck);
            CoinThrown?.Invoke(this);
        }

        enum Move { Hop, Shake, Duck }

        void React(string line, Move move)
        {
            if (reaction != null) StopCoroutine(reaction);
            reaction = StartCoroutine(ReactRoutine(line, move));
        }

        IEnumerator ReactRoutine(string line, Move move)
        {
            if (!string.IsNullOrEmpty(line) && Cycle.State != CustomerState.Leaving) ShowBubble(line);
            // A move already under way is left to finish: stopping it halfway would leave the body or head tilted.
            if (move == Move.Hop)
            {
                if (hop == null) hop = StartCoroutine(Hop());
            }
            else if (move == Move.Duck)
            {
                if (duck == null) duck = StartCoroutine(Duck());
            }
            else if (head != null && shake == null) shake = StartCoroutine(Shake());
            yield return new WaitForSeconds(ReactionSeconds);
            RestoreBubble();
            reaction = null;
        }

        /// <summary>After a reaction the bubble goes back to what it showed: the order, or the thanks.</summary>
        void RestoreBubble()
        {
            if (Cycle == null) return;
            if (Cycle.State == CustomerState.Waiting)
            {
                ShowOrderBubble(Order, Profile);
                if (Seat != null && Seat.Tray != null) ShowExtras(Seat.Tray.Extras);
            }
            else if (Cycle.State == CustomerState.Eating) ShowBubble(thanksText);
            else if (Cycle.State == CustomerState.Arriving) ShowBubble(null); // standing, nothing ordered yet
        }

        /// <summary>Ducks down in the seat and comes back up, then shakes its head. Like the hop, it adds and takes back its own offset.</summary>
        IEnumerator Duck()
        {
            const float seconds = 0.45f, depth = 0.22f;
            float applied = 0f;
            for (float t = 0f; t < seconds && body != null; t += Time.deltaTime)
            {
                float d = Mathf.Sin(t / seconds * Mathf.PI) * depth;
                body.localPosition += Vector3.down * (d - applied);
                applied = d;
                yield return null;
            }
            if (body != null) body.localPosition += Vector3.up * applied;
            duck = null;
            if (head != null && shake == null) shake = StartCoroutine(Shake());
        }

        /// <summary>A little hop in the seat (laughing). It adds and takes back its own offset, so sitting down is not disturbed.</summary>
        IEnumerator Hop()
        {
            const float seconds = 0.5f, height = 0.05f;
            float applied = 0f;
            for (float t = 0f; t < seconds && body != null; t += Time.deltaTime)
            {
                float h = Mathf.Abs(Mathf.Sin(t / seconds * Mathf.PI * 2f)) * height;
                body.localPosition += Vector3.up * (h - applied);
                applied = h;
                yield return null;
            }
            if (body != null) body.localPosition -= Vector3.up * applied;
            hop = null;
        }

        void Update()
        {
            if (Cycle == null) return;
            if (Seat == null) // waiting on foot: patience does not run until it sits
            {
                if (waitSpot != null && MoveTowards(waitSpot.position)) transform.rotation = waitSpot.rotation;
                return;
            }
            switch (Cycle.State)
            {
                case CustomerState.Arriving:
                    if (MoveTowards(Seat.SeatPoint.position)) SitDown();
                    break;
                case CustomerState.Waiting:
                case CustomerState.Eating:
                    Cycle.Tick(Time.deltaTime);
                    UpdateFace();
                    if (Cycle.State == CustomerState.Leaving) StandUp();
                    break;
                case CustomerState.Leaving:
                    if (MoveTowards(door))
                    {
                        Left?.Invoke(this);
                        Destroy(gameObject);
                    }
                    break;
            }
            FaceBubbleToPlayer();
        }

        void SitDown()
        {
            transform.rotation = Seat.SeatPoint.rotation;
            sitOffset = look != null ? look.SeatedLift(seatHeight) : -sitDrop;
            if (body != null) body.localPosition += Vector3.up * sitOffset;
            look?.Sit(true);
            seated = true;
            Cycle.Sit();
            Seat.OpenOrder(Order);
            ShowOrderBubble(Order, Profile);
            Debug.Log("[Customer] Se sienta en " + Seat.name + " y pide " + Order.DisplayName);
        }

        void StandUp()
        {
            if (seated && body != null) body.localPosition -= Vector3.up * sitOffset;
            if (seated) look?.Sit(false);
            seated = false;
            if (Cycle.LeftAngry)
            {
                ShowBubble("¡Me voy!");
                Debug.Log("[Customer] Se va enojado de " + Seat.name + " sin comer");
                LeftAngry?.Invoke(this);
            }
            else
            {
                ShowBubble(null);
                Debug.Log("[Customer] Terminó de comer y se va de " + Seat.name);
            }
            int coins = Seat.LeaveTip(Cycle, TipBonus, Profile, TipMultiplier).Count;
            if (coins > 0)
                Debug.Log("[Customer] Deja " + coins + " moneda(s) junto a la bandeja de " + Seat.name +
                          (TipBonus > 0 ? " (+" + TipBonus + " por el combo)" : ""));
            ReleaseSeat();
        }

        void ReleaseSeat()
        {
            if (released || Seat == null) return;
            released = true;
            Seat.Release(this);
        }

        void OnDestroy()
        {
            // Covers the scene being unloaded mid-visit.
            ReleaseSeat();
        }

        /// <summary>Walks on the floor towards a point; returns true on arrival.</summary>
        bool MoveTowards(Vector3 target)
        {
            target.y = transform.position.y;
            var to = target - transform.position;
            if (to.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.position = Vector3.MoveTowards(transform.position, target, walkSpeed * Time.deltaTime);
            return (transform.position - target).sqrMagnitude < 1e-4f;
        }

        IEnumerator Shake()
        {
            var rest = head.localRotation;
            for (float t = 0f; t < shakeSeconds; t += Time.deltaTime)
            {
                float angle = Mathf.Sin(t / shakeSeconds * Mathf.PI * 4f) * shakeDegrees * (1f - t / shakeSeconds);
                head.localRotation = rest * Quaternion.Euler(0f, angle, 0f);
                yield return null;
            }
            head.localRotation = rest;
            shake = null;
        }

        /// <summary>Shows the profile's Blender character (or one at random) and puts the bubble above its head.</summary>
        void PickLook()
        {
            look = null;
            ChooseLook();
            FitHitBox();
        }

        void ChooseLook()
        {
            if (looks == null || looks.Length == 0) return;
            int index = Profile != null ? Profile.LookIndex : -1;
            look = index >= 0 && index < looks.Length ? looks[index] : looks[UnityEngine.Random.Range(0, looks.Length)];
            foreach (var l in looks)
                if (l?.Root != null) l.Root.SetActive(l == look);
            if (look.Head != null) head = look.Head;
            if (bubble != null)
            {
                var p = bubble.transform.localPosition;
                bubble.transform.localPosition = new Vector3(p.x, look.Height + bubbleGap, p.z);
            }
        }

        /// <summary>Fits the hit box to the look's height so a short child and a tall worker are hit where they are.</summary>
        void FitHitBox()
        {
            if (hitBox == null) return;
            float height = look != null ? look.Height : FallbackHeight;
            hitBox.direction = 1; // along the body's up
            hitBox.height = height;
            hitBox.radius = Mathf.Min(hitRadius, height / 2f);
            hitBox.center = new Vector3(0f, height / 2f, 0f);
        }

        void UpdateFace()
        {
            if (Cycle == null) return;
            if (look != null)
            {
                look.ShowMood(Cycle.Mood);
                return;
            }
            if (faceRenderer == null) return;
            var mood = Cycle.Mood;
            SetColor(faceRenderer, mood == CustomerMood.Happy ? happyColor : mood == CustomerMood.Angry ? angryColor : neutralColor);
        }

        void SetColor(Renderer r, Color c)
        {
            block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            r.SetPropertyBlock(block);
        }

        void ShowBubble(string text)
        {
            if (bubble == null) return;
            if (iconRow != null) iconRow.gameObject.SetActive(false);
            bubble.alignment = TextAlignmentOptions.Center;
            bubble.textWrappingMode = TextWrappingModes.Normal;
            bubble.enableAutoSizing = false;
            SetBackground(false);
            bubble.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (!string.IsNullOrEmpty(text)) bubble.text = text;
        }

        // ---- Order bubble with icons: the dish name on top, the ingredients as small models below.

        IconRow orderIcons, extraIcons;
        int orderIconCount;
        bool orderShown;

        void ShowOrderBubble(RecipeData order, CustomerProfile profile)
        {
            orderShown = false;
            if (bubble == null) return;
            // A customer with its own title ("lo de siempre") does not show what it wants: the grandma gives the hint.
            if (profile != null && !string.IsNullOrEmpty(profile.OrderTitle))
            {
                ShowBubble(profile.OrderTitle);
                return;
            }
            if (iconRow == null || !TryFillIcons(order)) // no models to show: the old text bubble
            {
                ShowBubble(OrderText(order, profile));
                return;
            }
            bubble.gameObject.SetActive(true);
            bubble.alignment = TextAlignmentOptions.Top;
            // One line: a long title shrinks to fit instead of wrapping over the icons.
            bubble.textWrappingMode = TextWrappingModes.NoWrap;
            bubble.enableAutoSizing = true;
            bubble.fontSizeMin = 0.35f;
            bubble.fontSizeMax = 0.7f;
            SetBackground(true);
            bubble.text = OrderTitle(order, profile);
            iconRow.gameObject.SetActive(true);
            orderShown = true;
            ShowExtras(null);
        }

        /// <summary>The bubble's backing is taller while it carries the icon row under the dish name.</summary>
        void SetBackground(bool withIcons)
        {
            var back = bubble.transform.Find("Background");
            if (back == null) return;
            var p = back.localPosition;
            back.localPosition = new Vector3(p.x, withIcons ? -0.01f : 0f, p.z);
            var s = back.localScale;
            back.localScale = new Vector3(s.x, withIcons ? 0.26f : 0.22f, s.z);
        }

        bool TryFillIcons(RecipeData order)
        {
            var ingredients = order.Ingredients;
            if (!IconRow.CanShow(ingredients)) return false;
            orderIcons ??= new IconRow(iconRow, "OrderIcon", false);
            orderIconCount = ingredients.Count;
            orderIcons.Show(ingredients, IconRow.CenteredStart(ingredients.Count, iconSpacing), iconSize, iconSpacing);
            return true;
        }

        /// <summary>
        /// The ingredients on the tray that were not ordered (from the tray): each one appears at the end of the row
        /// with a red cross, until the player takes it out. Null or empty clears the marks.
        /// </summary>
        public void ShowExtras(IReadOnlyList<IngredientData> extras)
        {
            extraIcons ??= iconRow != null ? new IconRow(iconRow, "ExtraIcon", true) : null;
            if (extraIcons == null) return;
            if (orderShown && extras != null && Cycle != null && Cycle.State == CustomerState.Waiting)
            {
                float edge = (orderIconCount - 1) / 2f * iconSpacing + iconSpacing * 1.3f;
                extraIcons.Show(extras, edge, iconSize, iconSpacing);
            }
            else extraIcons.Hide();
        }

        void FaceBubbleToPlayer()
        {
            if (bubble == null || !bubble.gameObject.activeSelf) return;
            var cam = Camera.main;
            var eye = cam != null ? cam.transform.position : Vector3.up * 1.2f;
            var away = bubble.transform.position - eye;
            if (away.sqrMagnitude > 1e-6f) bubble.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        /// <summary>The dish name, or the type's own title (A6).</summary>
        public static string OrderTitle(RecipeData order, CustomerProfile profile = null) =>
            profile != null && !string.IsNullOrEmpty(profile.OrderTitle) ? profile.OrderTitle : order.DisplayName;

        /// <summary>The order bubble as text, for when the ingredients have no model to show: title, then the names.</summary>
        public static string OrderText(RecipeData order, CustomerProfile profile = null)
        {
            var sb = new StringBuilder(OrderTitle(order, profile));
            sb.Append('\n');
            for (int i = 0; i < order.Ingredients.Count; i++)
            {
                if (i > 0) sb.Append(" + ");
                sb.Append(order.Ingredients[i] != null ? order.Ingredients[i].DisplayName : "?");
            }
            return sb.ToString();
        }
    }
}
