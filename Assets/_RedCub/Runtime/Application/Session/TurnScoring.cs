using System;
using RedCub.Domain;

namespace RedCub.Application
{
    internal readonly struct TurnScoring
    {
        public long Streak { get; }
        public int Multiplier { get; }
        public long PairScore { get; }
        public long RedScore { get; }
        public long OrderScore { get; }
        public int LeftProgress { get; }
        public int RightProgress { get; }
        public int OrdersCompleted { get; }
        public long Total => PairScore + RedScore + OrderScore;

        // Evaluate against the current orders. A replacement order only starts on the next turn.
        public TurnScoring(RunSnapshot state, MoveResult move)
        {
            Streak = move.PairCount == 0 ? 0 : GameSession.Add(state.streak, 1);
            Multiplier = (int)Math.Min(5, Streak);
            PairScore = 100L * move.PairCount * move.PairCount * Multiplier;
            RedScore = 50L * move.Destroyed * (state.mode == FreeModes.Cascade ? move.Destroyed : 1);

            int left = 0;
            int right = 0;
            if (state.mode == FreeModes.Orders)
            {
                var leftOrder = state.orders[0];
                var rightOrder = state.orders[1];
                left = leftOrder.progress;
                right = rightOrder.progress;
                foreach (var turnEvent in move.Events)
                {
                    if (turnEvent.Kind != TurnEventKind.Disappear) continue;
                    if (turnEvent.PairColor == leftOrder.color) left++;
                    if (turnEvent.PairColor == rightOrder.color) right++;
                }
            }

            LeftProgress = Math.Min(2, left);
            RightProgress = Math.Min(2, right);
            OrdersCompleted = (LeftProgress == 2 ? 1 : 0) + (RightProgress == 2 ? 1 : 0);
            OrderScore = 400L * OrdersCompleted + (OrdersCompleted == 2 ? 400 : 0);
        }
    }
}
