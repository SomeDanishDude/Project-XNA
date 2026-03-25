namespace Project_XNA
{
    public struct Recipe
    {
        public int[] InputIDs;
        public int[] InputCounts;
        public int OutputID;
        public int OutputCount;
        public int RequiredStation; // 0 = hand crafting, 12 = workbench, etc.
    }
}
