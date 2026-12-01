
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

public class MainMenuManager : MonoBehaviour
{
    public GameObject infoPanel;
    [SerializeField] private VideoPlayer backgroundVideoPlayer;
    [SerializeField] private string webGLVideoFileName = "StartPage.mp4";

    void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (backgroundVideoPlayer == null)
            return;

        backgroundVideoPlayer.isLooping = true;
        backgroundVideoPlayer.playOnAwake = false;
        backgroundVideoPlayer.prepareCompleted += PlayBackgroundVideo;

#if UNITY_WEBGL && !UNITY_EDITOR
        // WebGL cannot play embedded VideoClip assets. Stream the file from
        // StreamingAssets instead so the browser can decode it.
        backgroundVideoPlayer.source = VideoSource.Url;
        backgroundVideoPlayer.url = Application.streamingAssetsPath + "/" + webGLVideoFileName;
#endif

        backgroundVideoPlayer.Prepare();
    }

    private void PlayBackgroundVideo(VideoPlayer player)
    {
        player.prepareCompleted -= PlayBackgroundVideo;
        player.Play();
    }

    private void OnDestroy()
    {
        if (backgroundVideoPlayer != null)
            backgroundVideoPlayer.prepareCompleted -= PlayBackgroundVideo;
    }

    public void PlayGame()
    {
        SceneManager.LoadScene("IntroCinematic");
    }

    public void ShowInfo()
    {
        infoPanel.SetActive(true);
    }

    public void CloseInfo()
    {
        infoPanel.SetActive(false);
    }
}

