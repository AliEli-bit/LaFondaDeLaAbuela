namespace Fonda
{
    /// <summary>What to do with the customer who comes in now.</summary>
    public enum ArrivalAction { None, Seat, Stand }

    /// <summary>
    /// Where a new customer goes (GDD scene 3): to the first free seat while the scene allows more customers at the
    /// bar; with every seat taken, to wait on foot as long as the scene allows people waiting (peak hour: one).
    /// </summary>
    public static class ArrivalRule
    {
        /// <param name="seated">Customers who have a seat (sitting or walking to it).</param>
        /// <param name="maxSeated">How many the scene allows at the bar at once.</param>
        /// <param name="freeSeat">Index of the first free seat, -1 when every seat is taken.</param>
        /// <param name="waiting">Customers already waiting on foot.</param>
        /// <param name="maxWaiting">How many the scene allows waiting on foot.</param>
        public static ArrivalAction Decide(int seated, int maxSeated, int freeSeat, int waiting, int maxWaiting)
        {
            if (freeSeat >= 0) return seated < maxSeated ? ArrivalAction.Seat : ArrivalAction.None;
            return waiting < maxWaiting ? ArrivalAction.Stand : ArrivalAction.None;
        }
    }
}
