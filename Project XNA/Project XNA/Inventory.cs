namespace Project_XNA
{
    public class Inventory
    {
        public Item[] Slots;
        public int HotbarSize;
        public int SelectedSlot;

        public Inventory(int totalSlots, int hotbarSize)
        {
            Slots = new Item[totalSlots];
            HotbarSize = hotbarSize;
            SelectedSlot = 0;

            for (int i = 0; i < totalSlots; i++)
                Slots[i] = Item.Empty;
        }

        public Item GetSelectedItem()
        {
            return Slots[SelectedSlot];
        }

        /// <summary>
        /// Try to add an item to the inventory. Returns true if successfully added.
        /// First tries to stack with existing items, then fills empty slots.
        /// </summary>
        public bool AddItem(int itemID, int count)
        {
            // First pass: try to stack with existing matching items
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].ID == itemID && Slots[i].StackCount < Slots[i].MaxStack)
                {
                    int space = Slots[i].MaxStack - Slots[i].StackCount;
                    int toAdd = count < space ? count : space;
                    Slots[i].StackCount += toAdd;
                    count -= toAdd;
                    if (count <= 0) return true;
                }
            }

            // Second pass: find empty slots
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].IsEmpty)
                {
                    Slots[i] = Item.Create(itemID, count);
                    return true;
                }
            }

            return false; // Inventory full
        }

        /// <summary>
        /// Remove one item from the selected hotbar slot. Returns the item ID that was consumed.
        /// </summary>
        public int ConsumeSelected()
        {
            if (Slots[SelectedSlot].IsEmpty) return 0;

            int id = Slots[SelectedSlot].ID;
            Slots[SelectedSlot].StackCount--;

            if (Slots[SelectedSlot].StackCount <= 0)
                Slots[SelectedSlot] = Item.Empty;

            return id;
        }
    }
}
