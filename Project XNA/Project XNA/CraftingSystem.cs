using System.Collections.Generic;

namespace Project_XNA
{
    public static class CraftingSystem
    {
        public static readonly Recipe[] AllRecipes = new Recipe[]
        {
            // Hand crafting (RequiredStation = 0)
            new Recipe {
                InputIDs = new[] { BlockID.Wood }, InputCounts = new[] { 1 },
                OutputID = BlockID.Torch, OutputCount = 4, RequiredStation = BlockID.Air
            }, // 1 Wood -> 4 Torches

            new Recipe {
                InputIDs = new[] { BlockID.Wood }, InputCounts = new[] { 5 },
                OutputID = BlockID.Workbench, OutputCount = 1, RequiredStation = BlockID.Air
            }, // 5 Wood -> 1 Workbench

            new Recipe {
                InputIDs = new[] { BlockID.Wood }, InputCounts = new[] { 1 },
                OutputID = BlockID.Platform, OutputCount = 4, RequiredStation = BlockID.Air
            }, // 1 Wood -> 4 Wood Platforms

            new Recipe {
                InputIDs = new[] { BlockID.Stone, BlockID.Wood }, InputCounts = new[] { 1, 1 },
                OutputID = BlockID.Torch, OutputCount = 8, RequiredStation = BlockID.Workbench
            }, // 1 Stone + 1 Wood -> 8 Torches (at workbench)

            new Recipe {
                InputIDs = new[] { BlockID.Dirt }, InputCounts = new[] { 1 },
                OutputID = BlockID.DirtWall, OutputCount = 4, RequiredStation = BlockID.Air
            }, // 1 Dirt -> 4 Dirt Walls
        };

        /// <summary>
        /// Returns recipes that can be crafted with the current inventory at the given station.
        /// Station 0 = hand crafting (always available).
        /// </summary>
        public static List<Recipe> GetAvailableRecipes(Inventory inv, int station)
        {
            List<Recipe> available = new List<Recipe>();

            for (int r = 0; r < AllRecipes.Length; r++)
            {
                Recipe recipe = AllRecipes[r];

                // Check station requirement
                if (recipe.RequiredStation != BlockID.Air && recipe.RequiredStation != station)
                    continue;

                // Check all ingredients
                bool canCraft = true;
                for (int i = 0; i < recipe.InputIDs.Length; i++)
                {
                    if (!inv.HasItems(recipe.InputIDs[i], recipe.InputCounts[i]))
                    {
                        canCraft = false;
                        break;
                    }
                }

                if (canCraft)
                    available.Add(recipe);
            }

            return available;
        }

        /// <summary>
        /// Attempt to craft a recipe. Consumes ingredients and adds output. Returns true if successful.
        /// </summary>
        public static bool Craft(Inventory inv, Recipe recipe)
        {
            // Verify ingredients first
            for (int i = 0; i < recipe.InputIDs.Length; i++)
            {
                if (!inv.HasItems(recipe.InputIDs[i], recipe.InputCounts[i]))
                    return false;
            }

            // Verify output fits in inventory before consuming ingredients
            if (!inv.CanAddItem(recipe.OutputID, recipe.OutputCount))
                return false;

            // Consume ingredients
            for (int i = 0; i < recipe.InputIDs.Length; i++)
            {
                inv.ConsumeItems(recipe.InputIDs[i], recipe.InputCounts[i]);
            }

            // Add output
            inv.AddItem(recipe.OutputID, recipe.OutputCount);
            return true;
        }
    }
}
