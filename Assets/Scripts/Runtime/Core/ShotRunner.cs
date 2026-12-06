using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using IronKnuckle.Data;

namespace IronKnuckle.Core
{
    /// <summary>Review helper: run the player with "-ikShots folder" to save a still of every main screen, then quit.</summary>
    public class ShotRunner : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != "-ikShots") continue;
                var go = new GameObject("[ShotRunner]");
                DontDestroyOnLoad(go);
                go.AddComponent<ShotRunner>().StartCoroutine(go.GetComponent<ShotRunner>().Run(args[i + 1]));
            }
        }

        private IEnumerator Run(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            LocalizedUI.Record = true;
            yield return new WaitForSeconds(2.5f);
            yield return Shot(dir, "01_menu");
            SceneManager.LoadScene("WastelandHub");
            yield return new WaitForSeconds(3f);
            yield return Shot(dir, "02_hub");
            SceneManager.LoadScene("Garage");
            yield return new WaitForSeconds(3f);
            yield return Shot(dir, "03_garage");
            for (int a = 0; a < 7; a += 3)
            {
                GameManager.Instance?.StartQuickSparring((ArenaTheme)a);
                yield return new WaitForSeconds(4f);
                yield return Shot(dir, "04_arena" + a + "_a");
                yield return new WaitForSeconds(5f);
                yield return Shot(dir, "04_arena" + a + "_b");
            }
            var all = new System.Collections.Generic.List<string>(LocalizedUI.Seen);
            all.Sort();
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "untranslated.txt"), all);
            Application.Quit();
        }

        private IEnumerator Shot(string dir, string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
