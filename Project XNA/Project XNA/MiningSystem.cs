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

            int maxHp = blockId < BlockProperties.MaxHealth.Length ? BlockProperties.MaxHealth[blockId] : GameConfig.Mining.DefaultBlockHealth;
            return BlockDamage[key] >= maxHp;
        }

        public void RemoveDamage(int x, int y)
        {
            Point key = new Point(x, y);
            BlockDamage.Remove(key);
            BlockDamageTimers.Remove(key);
        }

        public void DecayDamage(float dt)
        {
            List<Point> healed = new List<Point>();
            foreach (var kvp in BlockDamageTimers)
            {
                if (kvp.Value - dt <= 0f)
                    healed.Add(kvp.Key);
            }

            List<Point> keys = new List<Point>(BlockDamageTimers.Keys);
            foreach (Point key in keys)
            {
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
            int maxHp = blockId < BlockProperties.MaxHealth.Length ? BlockProperties.MaxHealth[blockId] : GameConfig.Mining.DefaultBlockHealth;
            return (float)damage / maxHp;
        }

        public void Clear()
        {
            BlockDamage.Clear();
            BlockDamageTimers.Clear();
        }
    }
}
