
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using TMPro;

public class CinematicManager : MonoBehaviour
{
    public VideoPlayer videoPlayer;
    public string gameSceneName = "SampleScene";
    [SerializeField] private TMP_Text actionButtonLabel;
    [SerializeField] private string webGLVideoFileName = "StoryBoard Preview.mp4";

    private bool isLoading = false;
    private bool audioEnabled = false;

    void Start()
    {
        videoPlayer.isLooping = false;
        videoPlayer.playOnAwake = false;
        videoPlayer.loopPointReached += OnVideoFinished;
        videoPlayer.prepareCompleted += OnVideoPrepared;
        if (actionButtonLabel != null)
            actionButtonLabel.text = "Preparing...";

#if UNITY_WEBGL && !UNITY_EDITOR
        // WebGL cannot play embedded VideoClip assets. Stream the file from
        // StreamingAssets so the browser can decode its video and audio tracks.
        videoPlayer.source = VideoSource.Url;
        videoPlayer.url = Application.streamingAssetsPath + "/" + webGLVideoFileName;
#endif

        videoPlayer.Prepare();
    }

    void OnVideoPrepared(VideoPlayer player)
    {
        player.prepareCompleted -= OnVideoPrepared;
        if (isLoading)
            return;

        // Muted autoplay is allowed by browsers; sound is enabled from the
        // player's click on the existing button.
        player.SetDirectAudioMute(0, true);
        player.Play();

        if (actionButtonLabel != null)
            actionButtonLabel.text = "Turn Sound On";
    }

    void OnVideoFinished(VideoPlayer player)
    {
        StartGame();
    }

    public void SkipCinematic()
    {
        // Use the first click to unmute; use a later click to skip.
        if (!audioEnabled)
        {
            if (!videoPlayer.isPrepared || isLoading)
                return;

            videoPlayer.SetDirectAudioMute(0, false);
            audioEnabled = true;
            if (actionButtonLabel != null)
                actionButtonLabel.text = "Skip";
            return;
        }

        StartGame();
    }

    void StartGame()
    {
        if (isLoading)
            return;

        isLoading = true;
        videoPlayer.Stop();

        SceneManager.LoadScene(gameSceneName);
    }

    void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoFinished;
            videoPlayer.prepareCompleted -= OnVideoPrepared;
        }
    }
}
