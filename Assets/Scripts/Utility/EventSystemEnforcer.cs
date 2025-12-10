using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-1000)]
public class EventSystemEnforcer : MonoBehaviour
{
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
  static void Bootstrap()
  {
    if (FindObjectOfType<EventSystemEnforcer>() != null) return;
    var go = new GameObject("EventSystemEnforcer");
    DontDestroyOnLoad(go);
    go.AddComponent<EventSystemEnforcer>();
  }

  void Awake()
  {
    SceneManager.sceneLoaded += OnSceneLoaded;
    EnforceSingleEventSystem();
  }

  void OnDestroy()
  {
    SceneManager.sceneLoaded -= OnSceneLoaded;
  }

  void OnSceneLoaded(Scene scene, LoadSceneMode mode)
  {
    EnforceSingleEventSystem();
  }

  void EnforceSingleEventSystem()
  {
    var systems = FindObjectsOfType<EventSystem>();
    if (systems.Length <= 1) return;

    // 첫 번째 것만 남기고 나머지는 제거.
    for (int i = 1; i < systems.Length; i++)
    {
      Destroy(systems[i].gameObject);
    }
  }
}
