using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fonda
{
    /// <summary>
    /// The chalkboard shown when the game opens. The shift waits until the player presses "Empezar turno": the clock
    /// and the customer spawner stay off, so no time runs and nobody comes in. "Cómo jugar" swaps the board to the
    /// three steps of the game. When the shift closes, "Volver a jugar" appears under the summary and reloads the
    /// scene, back to the menu.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] FondaClock clock;
        [SerializeField] CustomerSpawner spawner;
        [Tooltip("The whole chalkboard; hidden once the shift starts.")]
        [SerializeField] GameObject board;
        [SerializeField] GameObject mainPage;
        [SerializeField] GameObject howToPage;
        [SerializeField] Button startButton;
        [SerializeField] Button howToButton;
        [SerializeField] Button backButton;
        [SerializeField] ShiftManager shift;
        [Tooltip("Shown under the end-of-shift summary.")]
        [SerializeField] GameObject replayPanel;
        [SerializeField] Button replayButton;

        public bool ShiftStarted { get; private set; }

        void Awake()
        {
            SetShiftRunning(false);
            ShowHowTo(false);
            if (replayPanel != null) replayPanel.SetActive(false);
        }

        void OnEnable()
        {
            if (startButton != null) startButton.onClick.AddListener(StartShift);
            if (howToButton != null) howToButton.onClick.AddListener(OpenHowTo);
            if (backButton != null) backButton.onClick.AddListener(CloseHowTo);
            if (replayButton != null) replayButton.onClick.AddListener(Replay);
            if (shift != null) shift.onShiftClosed.AddListener(ShowReplay);
        }

        void OnDisable()
        {
            if (startButton != null) startButton.onClick.RemoveListener(StartShift);
            if (howToButton != null) howToButton.onClick.RemoveListener(OpenHowTo);
            if (backButton != null) backButton.onClick.RemoveListener(CloseHowTo);
            if (replayButton != null) replayButton.onClick.RemoveListener(Replay);
            if (shift != null) shift.onShiftClosed.RemoveListener(ShowReplay);
        }

        public void StartShift()
        {
            if (ShiftStarted) return;
            ShiftStarted = true;
            if (board != null) board.SetActive(false);
            SetShiftRunning(true);
        }

        public void OpenHowTo() => ShowHowTo(true);

        public void CloseHowTo() => ShowHowTo(false);

        /// <summary>
        /// How the scene is loaded again. Replaceable because Play Mode tests load it outside the build scene list.
        /// </summary>
        public System.Action ReloadScene { get; set; } =
            () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        /// <summary>A fresh shift: the whole scene is loaded again, which opens on the menu.</summary>
        public void Replay() => ReloadScene();

        void ShowReplay()
        {
            if (replayPanel != null) replayPanel.SetActive(true);
        }

        void ShowHowTo(bool show)
        {
            if (mainPage != null) mainPage.SetActive(!show);
            if (howToPage != null) howToPage.SetActive(show);
        }

        void SetShiftRunning(bool running)
        {
            if (clock != null) clock.enabled = running;
            if (spawner != null) spawner.enabled = running;
        }
    }
}
