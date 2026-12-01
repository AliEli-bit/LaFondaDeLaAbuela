using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Fonda
{
    /// <summary>
    /// The recipe notebook at the left end of the bar (GDD §5). It is only read, never grabbed. Two pages: the step of
    /// the tutorial (the dish with its ingredients drawn, a line from the grandma, and the extra ingredient marked
    /// with a red cross) and, after the tutorial, the menu with every dish and its ingredients.
    /// </summary>
    public class RecipeBook : MonoBehaviour
    {
        [Serializable]
        public class MenuCell
        {
            public TextMeshPro Name;
            public Transform Icons;
        }

        [Header("Step page")]
        [SerializeField] GameObject stepPage;
        [SerializeField] TextMeshPro heading;
        [SerializeField] TextMeshPro line;
        [SerializeField] Transform stepIcons;

        [Header("Menu page")]
        [SerializeField] GameObject menuPage;
        [SerializeField] MenuCell[] cells = Array.Empty<MenuCell>();

        [Header("Icons (meters)")]
        [SerializeField] float stepIconSize = 0.085f;
        [SerializeField] float stepIconSpacing = 0.11f;
        [SerializeField] float menuIconSize = 0.05f;
        [SerializeField] float menuIconSpacing = 0.065f;
        [Tooltip("Tilt of the icons toward the reader; the notebook already leans back.")]
        [SerializeField] float iconTilt = -45f;

        IconRow stepRow, extraRow;
        IconRow[] cellRows;

        public bool ShowingMenu => menuPage != null && menuPage.activeSelf;
        public string Heading => heading != null ? heading.text : "";
        public string Line => line != null ? line.text : "";
        /// <summary>Ingredients drawn on the step page.</summary>
        public int StepIconCount => stepRow != null ? stepRow.Count : 0;
        /// <summary>Extra ingredients drawn (with a cross) on the step page.</summary>
        public int ExtraIconCount => extraRow != null ? extraRow.Count : 0;

        /// <summary>Shows a step: a heading, the grandma's line and the dish drawn as its ingredients, with the extras crossed out.</summary>
        public void ShowStep(string title, string text, IReadOnlyList<IngredientData> ingredients,
            IReadOnlyList<IngredientData> extras = null)
        {
            if (stepPage != null) stepPage.SetActive(true);
            if (menuPage != null) menuPage.SetActive(false);
            if (heading != null) heading.text = title;
            if (line != null) line.text = text;
            if (stepIcons == null) return;

            stepRow ??= new IconRow(stepIcons, "StepIcon", false, iconTilt);
            extraRow ??= new IconRow(stepIcons, "ExtraIcon", true, iconTilt);
            int count = ingredients != null ? ingredients.Count : 0;
            stepRow.Show(ingredients, IconRow.CenteredStart(count, stepIconSpacing), stepIconSize, stepIconSpacing);
            if (extras != null && extras.Count > 0)
                extraRow.Show(extras, (count - 1) / 2f * stepIconSpacing + stepIconSpacing * 1.4f, stepIconSize, stepIconSpacing);
            else extraRow.Hide();
        }

        /// <summary>Shows the menu: each dish by name with its ingredients drawn under it.</summary>
        public void ShowMenu(IReadOnlyList<RecipeData> menu)
        {
            if (stepPage != null) stepPage.SetActive(false);
            if (menuPage != null) menuPage.SetActive(true);
            if (cellRows == null || cellRows.Length != cells.Length)
            {
                cellRows = new IconRow[cells.Length];
                for (int i = 0; i < cells.Length; i++)
                    if (cells[i] != null && cells[i].Icons != null)
                        cellRows[i] = new IconRow(cells[i].Icons, "MenuIcon", false, iconTilt);
            }

            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i];
                if (cell == null) continue;
                bool used = menu != null && i < menu.Count && menu[i] != null;
                if (cell.Name != null)
                {
                    cell.Name.gameObject.SetActive(used);
                    if (used) cell.Name.text = menu[i].DisplayName;
                }
                if (cellRows[i] == null) continue;
                if (used)
                    cellRows[i].Show(menu[i].Ingredients, IconRow.CenteredStart(menu[i].Ingredients.Count, menuIconSpacing),
                        menuIconSize, menuIconSpacing);
                else cellRows[i].Hide();
            }
        }
    }
}
