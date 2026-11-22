
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneTransition : MonoBehaviour
{
    [Header("Settings")]
    public string sceneToLoad;

    private void OnTriggerEnter(Collider other)
    {
        // Legacy arcade colliders may remain in the authored Mars scene.
        if (gameObject.scene.name == "Main_Scene" || other.gameObject.scene.name == "Main_Scene") return;
        if (other.GetComponent<CharacterController>() != null)
        {
            SceneManager.LoadScene(sceneToLoad);
        }
    }
}
