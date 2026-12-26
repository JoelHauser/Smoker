using System;

namespace Smoker.Client
{
    /// <summary>What a box holds and how its lid stands. The model only shows this (CigarBoxModel), so opening, shutting, taking and
    /// putting back in any order can't leave a cigar drawn in an empty place. No Unity calls.</summary>
    internal sealed class CigarBoxState
    {
        private readonly CigarBoxDesign _design;
        private readonly bool[] _filled;

        public CigarBoxState(CigarBoxDesign design, int count)
        {
            _design = design;
            _filled = new bool[design.Capacity];
            Fill(count);
        }

        public float Lid { get; private set; }
        public int Count { get; private set; }
        public bool Shut => Lid <= 0f;
        public bool CanReach => Lid >= _design.LidClear;
        public bool Has(int slot) => slot >= 0 && slot < _filled.Length && _filled[slot];

        /// <summary>This many left, the rest taken in the order a hand takes them.</summary>
        public void Fill(int count)
        {
            Count = Math.Max(0, Math.Min(_filled.Length, count));
            for (var i = 0; i < _filled.Length; i++)
            {
                _filled[i] = i < Count;
            }
        }

        /// <summary>`left` in it as a smoke starts, the one it takes counted (that one's slot is CigarBoxDesign.TakenAt): the others go in a
        /// fixed order, the top layer first and nearest the hand first, so those left lie where they lay last time.</summary>
        public void FillAround(int left)
        {
            Fill(0);
            var taken = _design.TakenAt(left);
            foreach (var i in _design.KeepOrder(taken))
            {
                if (Count + 1 >= left)
                {
                    break;
                }

                _filled[i] = true;
                Count++;
            }

            if (left > 0)
            {
                _filled[taken] = true;
                Count++;
            }
        }

        /// <summary>One slot emptied whatever lies on it (the one the hands' own cigar lies in).</summary>
        public void Empty(int slot)
        {
            if (Has(slot))
            {
                _filled[slot] = false;
                Count--;
            }
        }

        public void SetLid(float degrees) => Lid = Math.Max(0f, Math.Min(CigarBoxDesign.LidLimit, degrees));

        /// <summary>The next one a hand would take: the top layer first, from the right. -1 when empty.</summary>
        public int Next()
        {
            for (var i = _filled.Length - 1; i >= 0; i--)
            {
                if (_filled[i])
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Nothing lies on top of it.</summary>
        public bool Free(int slot)
        {
            for (var above = slot + _design.Columns; above < _filled.Length; above += _design.Columns)
            {
                if (_filled[above])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Takes that cigar out: only one that is there, uncovered, with the lid up.</summary>
        public bool Take(int slot)
        {
            if (!Has(slot) || !CanReach || !Free(slot))
            {
                return false;
            }

            _filled[slot] = false;
            Count--;
            return true;
        }

        public bool PutBack(int slot)
        {
            if (slot < 0 || slot >= _filled.Length || _filled[slot] || !CanReach || !Free(slot) ||
                (slot >= _design.Columns && !_filled[slot - _design.Columns]))
            {
                return false;
            }

            _filled[slot] = true;
            Count++;
            return true;
        }
    }
}
