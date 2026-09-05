using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public class MiningSystem
    {
        public float MiningCooldown = 0f;
        public float PickaxeCooldownMax = GameConfig.Mining.PickaxeCooldown;
        public int PickaxeDamage = GameConfig.Mining.PickaxeDamage;
        public float BlockHealDelay = GameConfig.Mining.BlockHealDelay;

        public Dictionary<Point, int> BlockDamage = new Dictionary<Point, int>();
        public Dictionary<Point, float> BlockDamageTimers = new Dictionary<Point, float>();

        public bool DamageTile(int x, int y, int blockId)
        {
            Point key = new Point(x, y);
            if (!BlockDamage.ContainsKey(key))
                BlockDamage[key] = 0;

            BlockDamage[key] += PickaxeDamage;
            BlockDamageTimers[key] = BlockHealDelay;

            int maxHp = BlockProperties.GetMaxHealth(blockId);
            return BlockDamage[key] >= maxHp;
        }

        public void RemoveDamage(int x, int y)
        {
            Point key = new Point(x, y);
            BlockDamage.Remove(key);
            BlockDamageTimers.Remove(key);
        }

        private readonly List<Point> decayKeys = new List<Point>();

        public void DecayDamage(float dt)
        {
            if (BlockDamageTimers.Count == 0) return;
            decayKeys.Clear();
            foreach (Point key in BlockDamageTimers.Keys) decayKeys.Add(key);   // struct enumerator, no allocation
            for (int i = 0; i < decayKeys.Count; i++)
            {
                Point key = decayKeys[i];
                float timer = BlockDamageTimers[key] - dt;
                if (timer <= 0f)
                {
                    BlockDamage.Remove(key);
                    BlockDamageTimers.Remove(key);
                }
                else
                {
                    BlockDamageTimers[key] = timer;
                }
            }
        }

        public float GetDamagePercent(int x, int y, int blockId)
        {
            Point key = new Point(x, y);
            int damage;
            if (!BlockDamage.TryGetValue(key, out damage)) return 0f;
            int maxHp = BlockProperties.GetMaxHealth(blockId);
            return (float)damage / maxHp;
        }

        public void Clear()
        {
            BlockDamage.Clear();
            BlockDamageTimers.Clear();
        }
    }
}
