using UnityEngine;
using UnityEngine.SceneManagement;

// A zöld kijárat-téglalapra kerül (Box Collider, Is Trigger). Ha a játékos belép, betölti a főmenüt.
[RequireComponent(typeof(Collider))]
public class LevelExit : MonoBehaviour
{
    [SerializeField] string sceneName = "MainMenu";   // pontosan egyezzen a scene nevével

    bool used;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (used) return;

        // A játékost a Player tag vagy a CharacterController alapján ismeri fel
        bool isPlayer = other.CompareTag("Player") || other.GetComponentInParent<CharacterController>() != null;
        if (!isPlayer) return;

        used = true;

        // A menüben kell az egér, és ne maradjon megállítva az idő
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene(sceneName);
    }
}
