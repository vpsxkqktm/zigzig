using UnityEngine;
using UnityEngine.UI;

public class StartSceneUI : MonoBehaviour
{
  [SerializeField] Button startButton;

  void Awake()
  {
    if (startButton == null)
    {
      startButton = GetComponentInChildren<Button>();
    }

    if (startButton != null)
    {
      startButton.onClick.AddListener(OnStartClicked);
    }
    else
    {
      Debug.LogWarning("[StartSceneUI] startButton reference missing");
    }
  }

  void OnDestroy()
  {
    if (startButton != null)
    {
      startButton.onClick.RemoveListener(OnStartClicked);
    }
  }

  public void OnStartClicked()
  {
    MobilePuzzleSceneBootstrap.StartGameFromUI();
  }
}
