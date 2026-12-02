using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fonda
{
    /// <summary>
    /// The tutorial of scene 1 (GDD §4): follows the first customer through build, deliver and collect, showing each
    /// step in the recipe notebook with a line from the grandma (GDD §5: "a ver… hamburguesa sola, nomás"). Afterwards
    /// the notebook stays open on the menu. It only listens to the seats, trays and jar; nothing in the game depends on it.
    /// </summary>
    public class GrandmaTutorial : MonoBehaviour
    {
        [SerializeField] FondaClock clock;
        [SerializeField] CustomerSpawner spawner;
        [SerializeField] TipJar tipJar;
        [SerializeField] RecipeBook book;
        [Tooltip("The bar seats and, in the same order, their trays.")]
        [SerializeField] BarSeat[] seats = Array.Empty<BarSeat>();
        [SerializeField] Tray[] trays = Array.Empty<Tray>();

        readonly TutorialFlow flow = new TutorialFlow();
        readonly List<Action<IReadOnlyList<IngredientData>>> extrasHandlers = new List<Action<IReadOnlyList<IngredientData>>>();
        readonly List<Action<RecipeData>> orderHandlers = new List<Action<RecipeData>>();
        readonly List<Action<RecipeData>> correctHandlers = new List<Action<RecipeData>>();
        readonly List<Action<BarSeat, int>> tipHandlers = new List<Action<BarSeat, int>>();
        readonly List<Action<BarSeat>> freedHandlers = new List<Action<BarSeat>>();
        readonly Dictionary<Tray, IReadOnlyList<IngredientData>> extras = new Dictionary<Tray, IReadOnlyList<IngredientData>>();
        bool subscribed;
        int current = -1; // seat whose customer the tutorial is following

        /// <summary>The grandma says this line: the notebook shows it and her voice (S7) can play it.</summary>
        public event Action<TutorialStep, string> LineSaid;

        public TutorialStep Step => flow.Step;

        void OnEnable()
        {
            Subscribe();
            Refresh();
        }

        void OnDisable() => Unsubscribe();

        void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;
            for (int i = 0; i < seats.Length; i++)
            {
                int index = i;
                var seat = seats[i];
                if (seat != null)
                {
                    Action<RecipeData> opened = order => OnOrder(index, order);
                    Action<BarSeat, int> tip = (_, __) => { flow.TipLeft(); Refresh(); };
                    Action<BarSeat> freed = _ => OnFreed(index);
                    orderHandlers.Add(opened);
                    tipHandlers.Add(tip);
                    freedHandlers.Add(freed);
                    seat.OrderOpened += opened;
                    seat.TipLeft += tip;
                    seat.Freed += freed;
                }
                var tray = i < trays.Length ? trays[i] : null;
                if (tray != null)
                {
                    Action<IReadOnlyList<IngredientData>> changed = list => OnExtras(index, list);
                    Action<RecipeData> correct = _ => { if (index == current) { flow.DishDelivered(); Refresh(); } };
                    extrasHandlers.Add(changed);
                    correctHandlers.Add(correct);
                    tray.ExtrasChanged += changed;
                    tray.OrderCorrect += correct;
                }
            }
            if (tipJar != null) tipJar.TipBanked += OnTipBanked;
            if (clock != null) clock.PhaseChanged += OnPhaseChanged;
        }

        void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            int o = 0, t = 0, f = 0, e = 0, c = 0;
            for (int i = 0; i < seats.Length; i++)
            {
                var seat = seats[i];
                if (seat != null)
                {
                    seat.OrderOpened -= orderHandlers[o++];
                    seat.TipLeft -= tipHandlers[t++];
                    seat.Freed -= freedHandlers[f++];
                }
                var tray = i < trays.Length ? trays[i] : null;
                if (tray != null)
                {
                    tray.ExtrasChanged -= extrasHandlers[e++];
                    tray.OrderCorrect -= correctHandlers[c++];
                }
            }
            orderHandlers.Clear();
            tipHandlers.Clear();
            freedHandlers.Clear();
            extrasHandlers.Clear();
            correctHandlers.Clear();
            if (tipJar != null) tipJar.TipBanked -= OnTipBanked;
            if (clock != null) clock.PhaseChanged -= OnPhaseChanged;
        }

        void OnOrder(int seat, RecipeData order)
        {
            if (!flow.Active || order == null) return;
            // The tutorial follows one customer at a time: the first to sit, until it leaves or is served.
            if (flow.Step == TutorialStep.Assemble || flow.Step == TutorialStep.Delivered) return;
            current = seat;
            flow.CustomerSat();
            Refresh();
        }

        void OnExtras(int seat, IReadOnlyList<IngredientData> list)
        {
            extras[trays[seat]] = list;
            if (seat == current) Refresh();
        }

        void OnFreed(int seat)
        {
            if (seat != current) return;
            flow.SeatFreed();
            Refresh();
        }

        void OnTipBanked(int value, int total)
        {
            flow.TipBanked();
            Refresh();
        }

        void OnPhaseChanged(ShiftPhase phase)
        {
            flow.PhaseChanged(phase);
            Refresh();
        }

        /// <summary>Puts on the notebook what the current step asks for.</summary>
        void Refresh()
        {
            if (book == null) return;
            var order = current >= 0 && current < trays.Length && trays[current] != null ? trays[current].Order : null;
            switch (flow.Step)
            {
                case TutorialStep.WaitingForCustomer:
                    Say(TutorialStep.WaitingForCustomer, "¡A ver, a ver, a trabajar!", "Ya viene el primer cliente.", null, null);
                    break;
                case TutorialStep.Assemble:
                    if (order == null) goto case TutorialStep.WaitingForCustomer;
                    extras.TryGetValue(trays[current], out var wrong);
                    bool hasExtra = wrong != null && wrong.Count > 0;
                    Say(TutorialStep.Assemble, order.DisplayName,
                        hasExtra ? "¡Eso no lo pidió! Sacalo de la bandeja."
                                 : "A ver… " + order.DisplayName.ToLowerInvariant() + ".\nAgarrá lo que pide y soltalo en la bandeja.",
                        order.Ingredients, wrong);
                    break;
                case TutorialStep.Delivered:
                    Say(TutorialStep.Delivered, "¡Listo!", "El cliente toma su plato.\nYa te va a pagar.", null, null);
                    break;
                case TutorialStep.Collect:
                    Say(TutorialStep.Collect, "A cobrar", "Agarrá las monedas y echalas al frasco.", null, null);
                    break;
                default:
                    book.ShowMenu(spawner != null ? spawner.Menu : null);
                    break;
            }
        }

        string lastLine;

        void Say(TutorialStep step, string title, string text, IReadOnlyList<IngredientData> ingredients,
            IReadOnlyList<IngredientData> wrong)
        {
            book.ShowStep(title, text, ingredients, wrong);
            string said = title + "|" + text;
            if (said == lastLine) return; // the same line again (an extra moved): do not repeat it for the voice
            lastLine = said;
            LineSaid?.Invoke(step, text);
        }
    }
}
