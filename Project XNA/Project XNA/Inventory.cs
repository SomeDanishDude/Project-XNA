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
        /// Check if the inventory has space for the given item without modifying state.
        /// </summary>
        public bool CanAddItem(int itemID, int count)
        {
            int remaining = count;

            // Check existing stacks
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].ID == itemID && Slots[i].StackCount < Slots[i].MaxStack)
                {
                    int space = Slots[i].MaxStack - Slots[i].StackCount;
                    remaining -= space;
                    if (remaining <= 0) return true;
                }
            }

            // Check empty slots
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].IsEmpty)
                    return true;
            }

            return false;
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

        /// <summary>
        /// Check if the inventory contains at least 'count' of the given item ID.
        /// </summary>
        public bool HasItems(int itemID, int count)
        {
            int total = 0;
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].ID == itemID)
                {
                    total += Slots[i].StackCount;
                    if (total >= count) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Consume 'count' items of the given ID from the inventory. Spreads across multiple slots.
        /// </summary>
        public void ConsumeItems(int itemID, int count)
        {
            int remaining = count;
            for (int i = 0; i < Slots.Length && remaining > 0; i++)
            {
                if (Slots[i].ID == itemID)
                {
                    int take = remaining < Slots[i].StackCount ? remaining : Slots[i].StackCount;
                    Slots[i].StackCount -= take;
                    remaining -= take;
                    if (Slots[i].StackCount <= 0)
                        Slots[i] = Item.Empty;
                }
            }
        }
    }
}
