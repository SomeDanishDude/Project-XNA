namespace Project_XNA
{
    public struct Item
    {
        public int ID;        // 0 = Empty, 1 = Dirt, 2 = Stone, 3 = Copper, 4 = Iron
        public int StackCount;
        public int MaxStack;

        public static Item Empty
        {
            get { return new Item { ID = 0, StackCount = 0, MaxStack = 0 }; }
        }

        public bool IsEmpty
        {
            get { return ID == 0 || StackCount <= 0; }
        }

        public static string GetName(int id)
        {
            switch (id)
            {
                case 1: return "Dirt";
                case 2: return "Stone";
                case 3: return "Copper";
                case 4: return "Iron";
                case 5: return "Torch";
                case 6: return "Wood";
                case 7: return "Leaves";
                case 8: return "Acorn";
                case 9: return "Tall Grass";
                case 10: return "Flower";
                case 11: return "Platform";
                case 12: return "Workbench";
                case 13: return "Dirt Wall";
                default: return "Unknown";
            }
        }

        public static int GetMaxStack(int id)
        {
            return 999; // All blocks stack to 999 like Terraria
        }

        public static Item Create(int id, int count)
        {
            Item item = new Item();
            item.ID = id;
            item.StackCount = count;
            item.MaxStack = GetMaxStack(id);
            return item;
        }
    }
}
