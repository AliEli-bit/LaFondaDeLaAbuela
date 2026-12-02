namespace Fonda
{
    public enum TutorialStep
    {
        /// <summary>The shift is open and the first customer has not sat down yet.</summary>
        WaitingForCustomer,
        /// <summary>A customer ordered: the player builds the dish.</summary>
        Assemble,
        /// <summary>The customer took the dish and is eating.</summary>
        Delivered,
        /// <summary>The customer left coins: the player picks them up and puts them in the jar.</summary>
        Collect,
        /// <summary>The tutorial is over: the notebook shows the menu.</summary>
        Done
    }

    /// <summary>
    /// Steps of the tutorial of scene 1 (GDD §4): build, deliver, collect. Pure rules, driven by the game's events.
    /// A customer who leaves without being served, or who is served but leaves no coins, sends the tutorial back to
    /// waiting, and the next customer teaches build, deliver and collect again. The tutorial ends with the first tip in
    /// the jar, or when scene 1 is over, whichever comes first.
    /// </summary>
    public sealed class TutorialFlow
    {
        public TutorialStep Step { get; private set; } = TutorialStep.WaitingForCustomer;

        public bool Active => Step != TutorialStep.Done;

        /// <summary>A customer sat down and ordered.</summary>
        public void CustomerSat()
        {
            if (Step == TutorialStep.WaitingForCustomer || Step == TutorialStep.Collect) Step = TutorialStep.Assemble;
        }

        /// <summary>The tray matched the order and the customer took the dish.</summary>
        public void DishDelivered()
        {
            if (Step == TutorialStep.Assemble) Step = TutorialStep.Delivered;
        }

        /// <summary>The customer left coins by the tray.</summary>
        public void TipLeft()
        {
            if (Step == TutorialStep.Delivered) Step = TutorialStep.Collect;
        }

        /// <summary>A coin went into the jar.</summary>
        public void TipBanked()
        {
            if (Step == TutorialStep.Collect) Step = TutorialStep.Done;
        }

        /// <summary>
        /// A seat was freed. If its customer never got the dish (patience ran out), or got it but left no coins (the tip
        /// was zero, so <see cref="TipLeft"/> never came), wait for the next one. After coins were left it stays on
        /// <see cref="TutorialStep.Collect"/>.
        /// </summary>
        public void SeatFreed()
        {
            if (Step == TutorialStep.Assemble || Step == TutorialStep.Delivered) Step = TutorialStep.WaitingForCustomer;
        }

        /// <summary>The Fonda clock moved to another scene: past the opening the tutorial is over.</summary>
        public void PhaseChanged(ShiftPhase phase)
        {
            if (phase != ShiftPhase.Opening) Step = TutorialStep.Done;
        }
    }
}
