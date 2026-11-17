using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

/// <summary>
/// Plays a blockout cinematic the way section 13 of the design document describes a
/// screen cinematic: a live camera films a hidden set, and the picture shows on a
/// cutscene screen in front of the player, who stays free to move.
///
/// It plays for the local player only and syncs nothing. Everything it shows is a
/// function of one clock, so it can start anywhere and can skip ranges of time, which
/// is how the short cut works.
///
/// The shot list comes from EwCine01Data, which Tools/cine/bake.py writes. The objects
/// it drives are built by the menu item Edenward > Build opening cinematic prototype,
/// and are found by name under this object:
///   Stage/Camera, Stage/Sets/[set]/..., Screen/Fade, Screen/Card, Screen/CardSub,
///   Screen/Speaker, Screen/Line, Screen/Note, Screen/Slate.
///
/// Interact with this object to play, and again to skip.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwCinePlayer : UdonSharpBehaviour
{
    [Header("Playback")]
    [Tooltip("Play only the shots marked as core. A shorter cut, to compare lengths.")]
    public bool shortCut = false;
    [Tooltip("Start this many seconds into the full cut. For checking a late shot quickly.")]
    public float startAt = 0f;
    [Tooltip("Start by itself one second after the world loads.")]
    public bool playOnStart = false;

    [Header("Screen")]
    [Tooltip("Move the screen in front of the player when the cinematic starts.")]
    public bool placeInFront = true;
    [Tooltip("How far in front of the player the screen is placed, in metres.")]
    public float screenDistance = 3.4f;
    [Tooltip("Show the shot number, the time and what the shot is meant to show.")]
    public bool showSlate = true;
    [Tooltip("Show the sound and music notes, which stand in for audio.")]
    public bool showNotes = true;

    [Header("When it ends")]
    [Tooltip("Each of these receives _OnCinematicEnd when the cinematic ends or is skipped.")]
    public UdonBehaviour[] listeners;

    // ---- objects found under this one ----
    private GameObject stage;
    private Transform setsT;
    private Camera cam;
    private Transform camT;
    private Transform screenT;
    private Image fadeImage;
    private Text cardText;
    private Text cardSubText;
    private Text speakerText;
    private Text lineText;
    private Text noteText;
    private Text slateText;
    private GameObject[] setRoots;
    private Transform[] trackT;

    // ---- the baked shot list ----
    private float length;
    private string[] shotName;
    private string[] shotSlate;
    private float[] shotStart;
    private float[] shotLength;
    private int[] shotSet;
    private int[] shotEase;
    private float[] shotShake;
    private float[] shotFov;
    private Vector3[] shotCam;
    private Color[] shotSky;
    private float[] shortRanges;
    private int[] setTrackStart;
    private int[] setTrackCount;
    private int[] trackKeyStart;
    private int[] trackKeyCount;
    private float[] keyTime;
    private Vector3[] keyPos;
    private Vector3[] keyRot;
    private Vector3[] keyScl;
    private int[] keyEase;
    private string[] speakerName;
    private Color[] speakerColour;
    private float[] lineStart;
    private float[] lineLength;
    private int[] lineSpeaker;
    private string[] lineWords;
    private float[] noteStart;
    private float[] noteLength;
    private string[] noteWords;
    private float[] cardStart;
    private float[] cardLength;
    private string[] cardTitle;
    private string[] cardSub;
    private float[] fadeTime;
    private Color[] fadeColour;
    private float[] fadeAlpha;

    // ---- playback state ----
    private bool ready;
    private bool playing;
    private float clock;          // seconds on the full cut
    private int rangeIx;          // which kept range of the short cut we are in
    private int shotIx;
    private int activeSet;
    private int[] trackState;     // 0 moving or unknown, 1 resting on its first key, 2 resting on its last
    private int[] trackCursor;
    private int lineIx;
    private int noteIx;
    private int cardIx;
    private int fadeIx;
    private int shownLine;
    private int shownNote;
    private int shownCard;
    private int shownSecond;
    private float shownFade;

    private void Start()
    {
        Transform stageT = transform.Find("Stage");
        screenT = transform.Find("Screen");
        if (stageT == null || screenT == null)
        {
            Debug.LogError("[EwCine] No Stage or Screen under this object. Build them with Edenward > Build opening cinematic prototype.");
            return;
        }
        stage = stageT.gameObject;
        setsT = stageT.Find("Sets");
        camT = stageT.Find("Camera");
        if (setsT == null || camT == null)
        {
            Debug.LogError("[EwCine] The Stage has no Sets or no Camera.");
            return;
        }
        cam = camT.GetComponent<Camera>();
        fadeImage = FindImage("Fade");
        cardText = FindText("Card");
        cardSubText = FindText("CardSub");
        speakerText = FindText("Speaker");
        lineText = FindText("Line");
        noteText = FindText("Note");
        slateText = FindText("Slate");
        if (cam == null || fadeImage == null || cardText == null || cardSubText == null || speakerText == null
            || lineText == null || noteText == null || slateText == null)
        {
            Debug.LogError("[EwCine] The Screen is missing one of Fade, Card, CardSub, Speaker, Line, Note, Slate, or the Camera has no Camera component.");
            return;
        }

        LoadData();

        string[] setNames = EwCine01Data.SetNames();
        setRoots = new GameObject[setNames.Length];
        for (int i = 0; i < setNames.Length; i++)
        {
            Transform s = setsT.Find(setNames[i]);
            if (s == null)
            {
                Debug.LogError("[EwCine] Set not found: " + setNames[i] + ". Build the prototype again after baking.");
                return;
            }
            setRoots[i] = s.gameObject;
            setRoots[i].SetActive(false);
        }

        string[] paths = EwCine01Data.TrackPath();
        trackT = new Transform[paths.Length];
        trackState = new int[paths.Length];
        trackCursor = new int[paths.Length];
        int missing = 0;
        for (int k = 0; k < paths.Length; k++)
        {
            trackT[k] = setsT.Find(paths[k]);
            if (trackT[k] == null)
            {
                trackKeyCount[k] = 0;      // a track with no keys is skipped
                missing++;
            }
        }
        if (missing > 0)
        {
            Debug.LogWarning("[EwCine] " + missing.ToString() + " moving objects were not found. The scene is older than the baked data: build the prototype again.");
        }

        cam.enabled = false;
        stage.SetActive(false);
        activeSet = -1;
        ready = true;
        ShowIdle();
        Debug.Log("[EwCine] Ready. " + shotStart.Length.ToString() + " shots, " + Clock(length) + " full, "
            + Clock(EwCine01Data.ShortLength) + " short, " + paths.Length.ToString() + " moving objects.");
        if (playOnStart)
        {
            SendCustomEventDelayedSeconds("_Play", 1.0f);
        }
    }

    private Text FindText(string childName)
    {
        Transform t = screenT.Find(childName);
        if (t == null) return null;
        return t.GetComponent<Text>();
    }

    private Image FindImage(string childName)
    {
        Transform t = screenT.Find(childName);
        if (t == null) return null;
        return t.GetComponent<Image>();
    }

    private void LoadData()
    {
        length = EwCine01Data.Length;
        shotName = EwCine01Data.ShotName();
        shotSlate = EwCine01Data.ShotSlate();
        shotStart = EwCine01Data.ShotStart();
        shotLength = EwCine01Data.ShotLength();
        shotSet = EwCine01Data.ShotSet();
        shotEase = EwCine01Data.ShotEase();
        shotShake = EwCine01Data.ShotShake();
        shotFov = EwCine01Data.ShotFov();
        shotCam = EwCine01Data.ShotCam();
        shotSky = EwCine01Data.ShotSky();
        shortRanges = EwCine01Data.ShortRanges();
        setTrackStart = EwCine01Data.SetTrackStart();
        setTrackCount = EwCine01Data.SetTrackCount();
        trackKeyStart = EwCine01Data.TrackKeyStart();
        trackKeyCount = EwCine01Data.TrackKeyCount();
        keyTime = EwCine01Data.KeyTime();
        keyPos = EwCine01Data.KeyPos();
        keyRot = EwCine01Data.KeyRot();
        keyScl = EwCine01Data.KeyScl();
        keyEase = EwCine01Data.KeyEase();
        speakerName = EwCine01Data.SpeakerName();
        speakerColour = EwCine01Data.SpeakerColour();
        lineStart = EwCine01Data.LineStart();
        lineLength = EwCine01Data.LineLength();
        lineSpeaker = EwCine01Data.LineSpeaker();
        lineWords = EwCine01Data.LineText();
        noteStart = EwCine01Data.NoteStart();
        noteLength = EwCine01Data.NoteLength();
        noteWords = EwCine01Data.NoteText();
        cardStart = EwCine01Data.CardStart();
        cardLength = EwCine01Data.CardLength();
        cardTitle = EwCine01Data.CardTitle();
        cardSub = EwCine01Data.CardSub();
        fadeTime = EwCine01Data.FadeTime();
        fadeColour = EwCine01Data.FadeColour();
        fadeAlpha = EwCine01Data.FadeAlpha();
    }

    public override void Interact()
    {
        if (!ready) return;
        if (playing)
        {
            _Skip();
        }
        else
        {
            _Play();
        }
    }

    /// <summary>Starts the cinematic for the local player.</summary>
    public void _Play()
    {
        if (!ready || playing) return;

        clock = startAt;
        if (clock < 0f) clock = 0f;
        rangeIx = 0;
        if (shortCut)
        {
            int ranges = shortRanges.Length / 2;
            while (rangeIx < ranges && clock >= shortRanges[rangeIx * 2 + 1]) rangeIx++;
            if (rangeIx >= ranges)
            {
                rangeIx = 0;
                clock = shortRanges[0];
            }
            else if (clock < shortRanges[rangeIx * 2])
            {
                clock = shortRanges[rangeIx * 2];
            }
        }
        else if (clock >= length)
        {
            clock = 0f;
        }

        for (int k = 0; k < trackState.Length; k++)
        {
            trackState[k] = 0;
            trackCursor[k] = trackKeyStart[k];
        }
        shotIx = -1;
        lineIx = 0;
        noteIx = 0;
        cardIx = 0;
        fadeIx = 0;
        shownLine = -2;
        shownNote = -2;
        shownCard = -2;
        shownSecond = -1;
        shownFade = -1f;

        if (placeInFront) PlaceScreen();
        stage.SetActive(true);
        cam.enabled = true;
        playing = true;
        InteractionText = "Skip the cinematic";
        Evaluate();
    }

    /// <summary>Stops the cinematic early.</summary>
    public void _Skip()
    {
        if (playing) Finish();
    }

    private void Finish()
    {
        playing = false;
        cam.enabled = false;
        if (activeSet >= 0) setRoots[activeSet].SetActive(false);
        activeSet = -1;
        stage.SetActive(false);
        ShowIdle();
        if (listeners != null)
        {
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != null) listeners[i].SendCustomEvent("_OnCinematicEnd");
            }
        }
    }

    private void ShowIdle()
    {
        fadeImage.color = new Color(0f, 0f, 0f, 1f);
        cardText.text = "EDENWARD";
        cardSubText.text = "Opening cinematic, blockout. Use the pedestal to play.";
        speakerText.text = "";
        lineText.text = "";
        noteText.text = "";
        slateText.text = "";
        InteractionText = "Play the opening cinematic";
    }

    private void PlaceScreen()
    {
        VRCPlayerApi player = Networking.LocalPlayer;
        if (!Utilities.IsValid(player)) return;
        VRCPlayerApi.TrackingData head = player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        Vector3 look = head.rotation * Vector3.forward;
        Vector3 flat = new Vector3(look.x, 0f, look.z);
        if (flat.sqrMagnitude < 0.0001f) flat = Vector3.forward;
        flat = flat.normalized;
        screenT.position = head.position + flat * screenDistance;
        // a canvas reads correctly when its forward axis points away from the viewer
        screenT.rotation = Quaternion.LookRotation(flat, Vector3.up);
    }

    private void Update()
    {
        if (!playing) return;

        float dt = Time.deltaTime;
        if (dt > 0.25f) dt = 0.25f;                   // a hitch does not swallow a shot
        clock += dt;

        if (shortCut)
        {
            int ranges = shortRanges.Length / 2;
            while (rangeIx < ranges && clock >= shortRanges[rangeIx * 2 + 1])
            {
                float over = clock - shortRanges[rangeIx * 2 + 1];
                rangeIx++;
                if (rangeIx < ranges) clock = shortRanges[rangeIx * 2] + over;
            }
            if (rangeIx >= ranges)
            {
                Finish();
                return;
            }
        }
        else if (clock >= length)
        {
            Finish();
            return;
        }

        Evaluate();
    }

    /// <summary>Puts the camera, the moving objects and the words where they belong at the current time.</summary>
    private void Evaluate()
    {
        float t = clock;

        // ---- which shot ----
        int was = shotIx;
        if (shotIx < 0) shotIx = 0;
        int shots = shotStart.Length;
        while (shotIx + 1 < shots && t >= shotStart[shotIx + 1]) shotIx++;
        int i = shotIx;
        if (i != was)
        {
            int setIx = shotSet[i];
            if (setIx != activeSet)
            {
                if (activeSet >= 0) setRoots[activeSet].SetActive(false);
                setRoots[setIx].SetActive(true);
                activeSet = setIx;
            }
            cam.backgroundColor = shotSky[i];
            shownSecond = -1;
        }

        // ---- the camera ----
        float u = Ease(shotEase[i], (t - shotStart[i]) / shotLength[i]);
        Vector3 pos = Vector3.Lerp(shotCam[i * 4], shotCam[i * 4 + 2], u);
        Vector3 look = Vector3.Lerp(shotCam[i * 4 + 1], shotCam[i * 4 + 3], u);
        float amp = shotShake[i];
        if (amp > 0f)
        {
            pos = pos + new Vector3(amp * Mathf.Sin(t * 37f), amp * Mathf.Sin(t * 29f + 1.3f), amp * 0.5f * Mathf.Sin(t * 23f + 2.1f));
        }
        camT.localPosition = pos;
        camT.localRotation = Quaternion.LookRotation(look - pos, Vector3.up);
        cam.fieldOfView = Mathf.Lerp(shotFov[i * 2], shotFov[i * 2 + 1], u);

        // ---- the moving objects of this set ----
        int k0 = setTrackStart[activeSet];
        int k1 = k0 + setTrackCount[activeSet];
        for (int k = k0; k < k1; k++)
        {
            int n = trackKeyCount[k];
            if (n == 0) continue;
            int a = trackKeyStart[k];
            int last = a + n - 1;
            int state = trackState[k];
            if (t <= keyTime[a])
            {
                if (state != 1)
                {
                    Transform first = trackT[k];
                    first.localPosition = keyPos[a];
                    first.localRotation = Quaternion.Euler(keyRot[a]);
                    first.localScale = keyScl[a];
                    trackState[k] = 1;
                }
                continue;
            }
            if (t >= keyTime[last])
            {
                if (state != 2)
                {
                    Transform done = trackT[k];
                    done.localPosition = keyPos[last];
                    done.localRotation = Quaternion.Euler(keyRot[last]);
                    done.localScale = keyScl[last];
                    trackState[k] = 2;
                }
                continue;
            }
            int c = trackCursor[k];
            while (c + 1 < last && keyTime[c + 1] <= t) c++;
            trackCursor[k] = c;
            trackState[k] = 0;
            float span = keyTime[c + 1] - keyTime[c];
            float w = 1f;
            if (span > 0.0001f) w = Ease(keyEase[c + 1], (t - keyTime[c]) / span);
            Transform tr = trackT[k];
            tr.localPosition = Vector3.Lerp(keyPos[c], keyPos[c + 1], w);
            tr.localRotation = Quaternion.Euler(Vector3.Lerp(keyRot[c], keyRot[c + 1], w));
            tr.localScale = Vector3.Lerp(keyScl[c], keyScl[c + 1], w);
        }

        // ---- the screen fade ----
        int fades = fadeTime.Length;
        while (fadeIx + 1 < fades && t >= fadeTime[fadeIx + 1]) fadeIx++;
        Color fc = fadeColour[fadeIx];
        float fa = fadeAlpha[fadeIx];
        if (fadeIx + 1 < fades && t > fadeTime[fadeIx])
        {
            float fspan = fadeTime[fadeIx + 1] - fadeTime[fadeIx];
            float fu = 1f;
            if (fspan > 0.0001f) fu = (t - fadeTime[fadeIx]) / fspan;
            fc = Color.Lerp(fc, fadeColour[fadeIx + 1], fu);
            fa = Mathf.Lerp(fa, fadeAlpha[fadeIx + 1], fu);
        }
        if (fa > 0.001f || shownFade > 0.001f || shownFade < 0f)
        {
            fadeImage.color = new Color(fc.r, fc.g, fc.b, fa);
            shownFade = fa;
        }

        // ---- title cards ----
        int cards = cardStart.Length;
        while (cardIx < cards && t >= cardStart[cardIx] + cardLength[cardIx]) cardIx++;
        int card = -1;
        if (cardIx < cards && t >= cardStart[cardIx]) card = cardIx;
        if (card != shownCard)
        {
            shownCard = card;
            cardText.text = card < 0 ? "" : cardTitle[card];
            cardSubText.text = card < 0 ? "" : cardSub[card];
        }

        // ---- spoken lines ----
        int lines = lineStart.Length;
        while (lineIx < lines && t >= lineStart[lineIx] + lineLength[lineIx]) lineIx++;
        int line = -1;
        if (lineIx < lines && t >= lineStart[lineIx]) line = lineIx;
        if (line != shownLine)
        {
            shownLine = line;
            if (line < 0)
            {
                speakerText.text = "";
                lineText.text = "";
            }
            else
            {
                int who = lineSpeaker[line];
                speakerText.text = speakerName[who];
                speakerText.color = speakerColour[who];
                lineText.text = lineWords[line];
            }
        }

        // ---- sound and music notes ----
        int notes = noteStart.Length;
        while (noteIx < notes && t >= noteStart[noteIx] + noteLength[noteIx]) noteIx++;
        int note = -1;
        if (showNotes && noteIx < notes && t >= noteStart[noteIx]) note = noteIx;
        if (note != shownNote)
        {
            shownNote = note;
            noteText.text = note < 0 ? "" : noteWords[note];
        }

        // ---- the slate ----
        int second = Mathf.FloorToInt(t);
        if (second != shownSecond)
        {
            shownSecond = second;
            if (showSlate)
            {
                slateText.text = shotName[i] + "   " + Clock(t) + " / " + Clock(length) + "\n" + shotSlate[i];
            }
            else
            {
                slateText.text = "";
            }
        }
    }

    /// <summary>The four easing curves of the shot list: 0 linear, 1 in, 2 out, 3 in and out.</summary>
    private float Ease(int code, float x)
    {
        if (x <= 0f) return 0f;
        if (x >= 1f) return 1f;
        if (code == 1) return x * x;
        if (code == 2) return 1f - (1f - x) * (1f - x);
        if (code == 3) return x * x * (3f - 2f * x);
        return x;
    }

    private string Clock(float seconds)
    {
        int whole = Mathf.FloorToInt(seconds);
        if (whole < 0) whole = 0;
        int m = whole / 60;
        int s = whole - m * 60;
        return m.ToString() + ":" + (s < 10 ? "0" : "") + s.ToString();
    }
}
