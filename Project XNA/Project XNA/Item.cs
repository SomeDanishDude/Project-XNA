namespace Project_XNA
{
    public struct Item
    {
        public int ID;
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
            return BlockRegistry.Get(id).Name;
        }

        public static int GetMaxStack(int id)
        {
            return BlockRegistry.Get(id).MaxStack;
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
