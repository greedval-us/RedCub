using RedCub.Domain;

namespace RedCub.Application
{
    public readonly struct MoveHint
    {
        public Direction Direction { get; }
        public long ScoreDelta { get; }
        public int PairCount { get; }

        internal MoveHint(Direction direction, long scoreDelta, int pairCount)
        {
            Direction = direction;
            ScoreDelta = scoreDelta;
            PairCount = pairCount;
        }
    }
}
