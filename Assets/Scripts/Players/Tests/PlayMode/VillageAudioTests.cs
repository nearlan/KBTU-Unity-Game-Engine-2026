#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RUSH.Players.Tests
{
    public class VillageAudioTests
    {
        private Keyboard keyboard;
        private int frameRate;
        private InputSettings.BackgroundBehavior backgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode editorInput;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            frameRate = Application.targetFrameRate;
            backgroundBehavior = InputSystem.settings.backgroundBehavior;
            editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("Audio test keyboard");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Stage01_Village.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return new WaitForSeconds(1f);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (keyboard != null && keyboard.added)
                InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
            Application.targetFrameRate = frameRate;
            yield return null;
        }

        [UnityTest]
        public IEnumerator FootstepsKeepPlayingOnFlatGround() => Run(0f, false);

        [UnityTest]
        public IEnumerator FootstepsKeepPlayingDownhill() => Run(28f, false);

        [UnityTest]
        public IEnumerator FootstepsKeepPlayingWhileSprintingDownhill() => Run(24f, true);

        [UnityTest]
        public IEnumerator FootstepsStopWhenJumping() => Run(0f, false, true);

        private IEnumerator Run(float slope, bool sprint, bool jump = false)
        {
            Application.targetFrameRate = 60;
            MonoBehaviour footsteps = Find("PlayerFootsteps");
            var source = footsteps.GetComponent<AudioSource>();
            var controller = footsteps.GetComponent<CharacterController>();
            Transform ramp = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            ramp.localScale = new Vector3(10f, 1f, 120f);
            ramp.SetPositionAndRotation(new Vector3(0f, 300f, 0f), Quaternion.Euler(slope, 0f, 0f));
            controller.enabled = false;
            footsteps.transform.SetPositionAndRotation(ramp.TransformPoint(0f, 0.5f, -0.4f) + Vector3.up * 0.1f, Quaternion.identity);
            controller.enabled = true;
            Physics.SyncTransforms();

            InputSystem.QueueStateEvent(keyboard, sprint ? new KeyboardState(Key.W, Key.LeftShift) : new KeyboardState(Key.W));
            yield return new WaitForSeconds(0.7f);

            int frames = 0;
            int airborne = 0;
            int silent = 0;
            int restarts = 0;
            int previous = source.timeSamples;
            Vector3 start = footsteps.transform.position;
            float end = Time.time + 3f;
            while (Time.time < end)
            {
                yield return null;
                frames++;
                if (!controller.isGrounded)
                    airborne++;
                if (!source.isPlaying)
                    silent++;
                int now = source.timeSamples;
                if (now < previous && previous < source.clip.samples * 0.9f)
                    restarts++;
                previous = now;
            }

            string report = $"slope {slope}, sprint {sprint}, clip {source.clip.name}, frames {frames}, airborne {airborne}, " +
                $"silent {silent}, restarts {restarts}, distance {Vector3.Distance(start, footsteps.transform.position):0.0}";
            Assert.AreEqual(0, silent + restarts, report);

            if (jump)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space));
                yield return new WaitForSeconds(0.25f);
                Assert.IsFalse(controller.isGrounded, "Player must be in the air.");
                Assert.IsFalse(source.isPlaying, "Footsteps must stop during a jump.");
                yield return new WaitForSeconds(1f);
                Assert.IsTrue(source.isPlaying, "Footsteps must resume after landing.");
            }

            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(source.isPlaying, "Footsteps must stop with the player.");
        }

        [UnityTest]
        public IEnumerator VillagePlaysAmbientSounds()
        {
            yield return new WaitForSeconds(5f);
            var sources = Find("AmbientAudio").GetComponentsInChildren<AudioSource>();
            Assert.AreEqual(2, sources.Count(s => s.loop && s.isPlaying && s.clip && s.volume > 0f));

            AudioSource[] fire = Object.FindObjectsByType<AudioSource>()
                .Where(s => s.clip && s.clip.name == "S_AMB_Loop_Campfire").ToArray();
            Assert.AreEqual(1, fire.Length);
            Assert.IsTrue(fire[0].isPlaying && fire[0].spatialBlend == 1f);
        }

        [UnityTest]
        public IEnumerator MainMenuPlaysMusicAndFadesOut()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return new WaitForSeconds(2.5f);
            MonoBehaviour ambience = Find("AmbientAudio");
            AudioSource[] sources = ambience.GetComponentsInChildren<AudioSource>().Where(s => s.loop).ToArray();
            Assert.AreEqual(2, sources.Count(s => s.isPlaying && s.clip && s.volume > 0f));
            Assert.IsTrue(sources.Any(s => s.clip.name == "S_AMB_Music_Menu"));

            MonoBehaviour menu = Find("MainMenuView");
            FindButton("MainMenuCanvas", "NewGameButton").onClick.Invoke();
            float lowest = 1f;
            float end = Time.realtimeSinceStartup + 30f;
            while (menu && Time.realtimeSinceStartup < end)
            {
                lowest = Mathf.Min(lowest, sources.Max(s => s ? s.volume : 1f));
                yield return null;
            }

            Assert.IsFalse(menu, "Village did not load");
            Assert.Less(lowest, 0.02f, "Menu music was cut instead of fading out");
            yield return new WaitForSeconds(1f);
            var village = Find("AmbientAudio").GetComponentsInChildren<AudioSource>();
            Assert.IsTrue(village.Any(s => s.isPlaying && s.clip.name == "S_AMB_Music_Village"));
        }

        [UnityTest]
        public IEnumerator PauseButtonsSoundWhileGameIsPaused()
        {
            MonoBehaviour pause = Find("PauseMenuView");
            pause.SendMessage("Pause");
            yield return null;
            Assert.IsTrue(AudioListener.pause);
            Assert.IsFalse(MenuSoundPlaying(), "Opening the pause menu must be silent");

            yield return Press("PauseMenuCanvas", "SettingsButton");
            yield return Press("PauseMenuCanvas", "BackButton");
            Button save = FindButton("PauseMenuCanvas", "SaveButton");
            if (!save.interactable)
            {
                Hover(save);
                Assert.IsFalse(MenuSoundPlaying(), "Disabled buttons must be silent");
            }

            pause.SendMessage("Resume");
            Assert.IsFalse(AudioListener.pause);
        }

        [UnityTest]
        public IEnumerator MainMenuButtonsSound()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/MainMenu.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return new WaitForSeconds(1f);
            yield return Press("MainMenuCanvas", "SettingsButton");
            yield return Press("MainMenuCanvas", "CloseButton");
        }

        private static IEnumerator Press(string canvas, string name)
        {
            Button button = FindButton(canvas, name);
            Hover(button);
            Assert.IsTrue(MenuSoundPlaying(), name + " hover");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsFalse(MenuSoundPlaying(), name + " hover must be short");
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            Assert.IsTrue(MenuSoundPlaying(), name + " click");
            yield return new WaitForSecondsRealtime(0.8f);
        }

        private static void Hover(Button button) =>
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);

        private static Button FindButton(string canvas, string name) =>
            GameObject.Find(canvas).GetComponentsInChildren<Button>(true).Single(b => b.name == name);

        private static bool MenuSoundPlaying()
        {
            GameObject host = GameObject.Find("Menu Sounds");
            return host && host.GetComponent<AudioSource>().isPlaying;
        }

        private static MonoBehaviour Find(string type) =>
            Object.FindObjectsByType<MonoBehaviour>().Single(b => b.GetType().Name == type);
    }
}
#endif
