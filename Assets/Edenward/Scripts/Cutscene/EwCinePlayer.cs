using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common;

/// <summary>
/// Plays a blockout cinematic the way section 13 of the design document describes a
/// screen cinematic: a live camera films a hidden set, and the picture shows on the
/// cutscene screen.
///
/// While it plays, the player is in the black room: a closed, unlit room that holds
/// nothing but the screen. The player is sent there when the cinematic starts and is
/// brought back when it ends or is skipped. Each player gets a room of their own, so
/// nobody sees or hears anyone else. The room is this client's own copy, moved to a
/// height picked from the player's number, which is why nothing has to be synced.
///
/// Every move is hidden by a fade. The player's view goes to black, the player is moved,
/// and the view comes up again: up on the screen in the room, and up on the world
/// afterwards. The fade is the Blind, a black sphere that follows the player's head and
/// draws over everything else.
///
/// It plays for the local player only and syncs nothing. Everything it shows is a
/// function of one clock on one timeline, so it can start anywhere and can skip ranges
/// of time. A cut is a list of the ranges to play: that is how the same shots serve the
/// prologue followed by the battle, the whole original, and the original's short cut.
///
/// The shot list comes from EwCine01Data, which Tools/cine/bake.py writes. The objects
/// it drives are built by the menu item Edenward > Build opening cinematic prototype,
/// and are found by name under this object:
///   Stage/Camera, Stage/Sets/[set]/..., Screen/Fade, Screen/Card, Screen/CardSub,
///   Screen/Speaker, Screen/Line, Screen/Note, Screen/Slate, Screen/Hint,
///   Room, Room/Seat, Room/ScreenSpot, Blind.
/// The room also holds Room/SkipButton, which carries EwCineSkipButton.
///
/// Interact with this object to play. To skip, use the Skip button in the room or press
/// jump twice. With the black room switched off, interact with this object again.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwCinePlayer : UdonSharpBehaviour
{
    [Header("Playback")]
    [Tooltip("Which cut to play, counting from 0. 0: the prologue, then the battle. 1: the prologue, then the whole original. 2: the original alone. 3: the original's short cut. The idle screen names the cut that is chosen.")]
    public int cut = 0;
    [Tooltip("Start this many seconds into the chosen cut. For checking a late shot quickly.")]
    public float startAt = 0f;
    [Tooltip("Start by itself one second after the world loads.")]
    public bool playOnStart = false;

    [Header("The black room")]
    [Tooltip("Send the player to the black room while the cinematic plays, and bring them back when it ends or is skipped.")]
    public bool useRoom = true;
    [Tooltip("Where the player goes when the cinematic ends. Leave empty to put them back where they stood.")]
    public Transform returnPoint;
    [Tooltip("Each player gets a room of their own. This client's room is raised by this many metres for each step of the player's number, far enough that voices do not carry between rooms.")]
    public float roomSpacing = 40f;

    [Header("Fades")]
    [Tooltip("Seconds the player's view takes to go to black, before they are sent to the room and before they are brought back. 0 makes it a hard cut.")]
    public float fadeOutSeconds = 0.5f;
    [Tooltip("Seconds the view takes to come up from black, on arriving in the room and on arriving back. 0 makes it a hard cut.")]
    public float fadeInSeconds = 1.0f;

    [Header("Screen")]
    [Tooltip("With the black room switched off: move the screen in front of the player when the cinematic starts.")]
    public bool placeInFront = true;
    [Tooltip("How far in front of the player the screen is placed, in metres.")]
    public float screenDistance = 3.4f;
    [Tooltip("Show the shot number, the time within the cut and what the shot is meant to show.")]
    public bool showSlate = true;
    [Tooltip("Show the notes at the top left: sound and music cues, transitions and page headings.")]
    public bool showNotes = true;

    [Header("When it starts and ends")]
    [Tooltip("Each of these receives _OnCinematicStart when the cinematic starts, and _OnCinematicEnd when it ends or is skipped. World music can stop and start on these.")]
    public UdonBehaviour[] listeners;

    private const int RoomSlots = 64;          // how many heights the rooms are spread over
    private const float SkipWindow = 3f;       // seconds in which a second press of jump skips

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
    private Text hintText;
    private GameObject[] setRoots;
    private Transform[] trackT;
    private GameObject room;
    private Transform roomT;
    private Transform seatT;
    private Transform spotT;
    private GameObject blind;
    private Transform blindT;
    private Material blindMaterial;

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
    private string[] cutName;
    private float[] cutLength;
    private int[] cutRangeStart;
    private int[] cutRangeCount;
    private float[] cutRanges;
    private int[] setTrackStart;
    private int[] setTrackCount;
    private int[] trackKeyStart;
    private int[] trackKeyCount;
    private float[] keyTime;
    private Vector3[] keyPos;
    private Vector3[] keyRot;
    private Vector3[] keyScl;
    private int[] keyEase;
    private int[] keyStill;                   // 1 where the step ending at that key changes nothing
    private float[] shotRoll;
    private float[] shotOrbit;                // degrees a shot's camera swings round the point it looks at                 // the Dutch angle at each shot's start and end, in degrees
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
    private int phase;            // 0 idle, 1 fading out before the room, 2 playing, 3 playing while fading out at the end
    private float phaseEnd;       // when the fade of phase 1 or 3 is over
    private bool pictureDone;     // the cut has reached its end and holds its last frame
    private float clock;          // seconds on the timeline
    private int cutIx;            // the cut being played
    private int rangeFirst;       // the cut's first pair in cutRanges
    private int rangeCount;       // how many pairs the cut has
    private int rangeIx;          // which of the cut's ranges we are in
    private float playedBefore;   // seconds of the cut that lie in the ranges already played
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

    // ---- the black room, the way back and the skip ----
    private Vector3 roomHome;         // where the room was built, in this object's space
    private Vector3 screenHomePos;    // where the screen stands when nothing plays
    private Quaternion screenHomeRot;
    private bool inRoom;
    private Vector3 cameFromPos;      // where the player stood when the cinematic started
    private Quaternion cameFromRot;
    private float skipArmedUntil;
    private float hintUntil;

    // ---- the fade: a black sphere around the player's head ----
    private bool blindOn;
    private float blindAlpha;         // 0 clear, 1 black
    private float blindFrom;
    private float blindTo;
    private float blindStart;
    private float blindSpan;
    private Vector3 blindPinPos;      // where the head will be after a teleport
    private int blindPinFrame;        // the fade stays at blindPinPos up to this frame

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
        hintText = FindText("Hint");
        screenHomePos = screenT.localPosition;
        screenHomeRot = screenT.localRotation;

        roomT = transform.Find("Room");
        if (roomT != null)
        {
            room = roomT.gameObject;
            seatT = roomT.Find("Seat");
            spotT = roomT.Find("ScreenSpot");
            roomHome = roomT.localPosition;
            room.SetActive(false);
        }
        if (useRoom && (room == null || seatT == null || spotT == null))
        {
            Debug.LogWarning("[EwCine] There is no Room with a Seat and a ScreenSpot under this object, so the cinematic will play where the player stands. Build the prototype again to get the black room.");
        }

        blindT = transform.Find("Blind");
        if (blindT != null)
        {
            MeshRenderer blindRenderer = blindT.GetComponent<MeshRenderer>();
            if (blindRenderer != null)
            {
                blind = blindT.gameObject;
                blindMaterial = blindRenderer.material;
                blindMaterial.color = new Color(0f, 0f, 0f, 0f);
                blind.SetActive(false);
            }
        }
        if (useRoom && blind == null && (fadeOutSeconds > 0f || fadeInSeconds > 0f))
        {
            Debug.LogWarning("[EwCine] There is no Blind under this object, so the moves to and from the room will be hard cuts. Build the prototype again to get the fades.");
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
        int chosen = ChosenCut();
        Debug.Log("[EwCine] Ready. " + shotStart.Length.ToString() + " shots on a timeline of " + Clock(length) + ", "
            + cutName.Length.ToString() + " cuts, " + paths.Length.ToString() + " moving objects. Chosen: cut " + chosen.ToString()
            + ", " + cutName[chosen] + ", " + Clock(cutLength[chosen]) + ".");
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
        cutName = EwCine01Data.CutName();
        cutLength = EwCine01Data.CutLength();
        cutRangeStart = EwCine01Data.CutRangeStart();
        cutRangeCount = EwCine01Data.CutRangeCount();
        cutRanges = EwCine01Data.CutRanges();
        setTrackStart = EwCine01Data.SetTrackStart();
        setTrackCount = EwCine01Data.SetTrackCount();
        trackKeyStart = EwCine01Data.TrackKeyStart();
        trackKeyCount = EwCine01Data.TrackKeyCount();
        keyTime = EwCine01Data.KeyTime();
        keyPos = EwCine01Data.KeyPos();
        keyRot = EwCine01Data.KeyRot();
        keyScl = EwCine01Data.KeyScl();
        keyEase = EwCine01Data.KeyEase();
        keyStill = EwCine01Data.KeyStill();
        shotRoll = EwCine01Data.ShotRoll();
        shotOrbit = EwCine01Data.ShotOrbit();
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
        if (phase != 0)
        {
            _Skip();
        }
        else
        {
            _Play();
        }
    }

    /// <summary>The cut that will play: the cut setting, or cut 0 when the setting names no cut.</summary>
    private int ChosenCut()
    {
        if (cut < 0 || cut >= cutRangeCount.Length) return 0;
        return cut;
    }

    /// <summary>
    /// Starts the cinematic for the local player. With the black room and its fades, the view
    /// goes to black first, and the cinematic begins when it is dark.
    /// </summary>
    public void _Play()
    {
        if (!ready || phase != 0) return;
        if (RoomReady() && blind != null && fadeOutSeconds > 0f)
        {
            phase = 1;
            phaseEnd = Time.time + fadeOutSeconds;
            InteractionText = "Cancel";
            FadeBlind(1f, fadeOutSeconds);
            return;
        }
        Begin();
    }

    /// <summary>Sets up the chosen cut, moves the player to the room and starts the clock.</summary>
    private void Begin()
    {
        cutIx = ChosenCut();
        rangeFirst = cutRangeStart[cutIx];
        rangeCount = cutRangeCount[cutIx];

        // startAt counts seconds of the cut, so walk the cut's ranges to find the place on the timeline
        float want = startAt;
        if (want < 0f) want = 0f;
        rangeIx = 0;
        playedBefore = 0f;
        clock = cutRanges[rangeFirst * 2];
        while (rangeIx < rangeCount)
        {
            float rangeStart = cutRanges[(rangeFirst + rangeIx) * 2];
            float span = cutRanges[(rangeFirst + rangeIx) * 2 + 1] - rangeStart;
            if (want < playedBefore + span)
            {
                clock = rangeStart + (want - playedBefore);
                break;
            }
            playedBefore += span;
            rangeIx++;
        }
        if (rangeIx >= rangeCount)
        {
            // startAt lies past the end of the cut: begin at the beginning
            rangeIx = 0;
            playedBefore = 0f;
            clock = cutRanges[rangeFirst * 2];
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

        bool entered = EnterRoom();
        if (!entered && placeInFront) PlaceScreen();
        stage.SetActive(true);
        cam.enabled = true;
        phase = 2;
        pictureDone = false;
        InteractionText = "Skip the cinematic";
        skipArmedUntil = 0f;
        ShowHint(entered ? "Use the Skip button beside you, or press jump twice" : "Press jump twice to skip", 6f);
        Evaluate();
        if (entered && blind != null)
        {
            // arrive in the dark, then come up on the screen
            if (fadeInSeconds > 0f)
            {
                SetBlind(1f);
                FadeBlind(0f, fadeInSeconds);
            }
            else
            {
                FadeBlind(0f, 0f);
            }
        }
        Tell("_OnCinematicStart");
    }

    /// <summary>
    /// Stops the cinematic early. In the black room the view goes to black first, and the
    /// picture keeps running underneath until it is dark. The Skip button in the room calls this.
    /// </summary>
    public void _Skip()
    {
        if (phase == 1)
        {
            // changed their mind before it began: come back up where they stand
            phase = 0;
            FadeBlind(0f, fadeInSeconds);
            ShowIdle();
            return;
        }
        if (phase == 2) BeginLeave();
    }

    /// <summary>Starts the fade to black that ends the cinematic, or ends it at once when there is no fade.</summary>
    private void BeginLeave()
    {
        if (inRoom && blind != null && fadeOutSeconds > 0f)
        {
            phase = 3;
            phaseEnd = Time.time + fadeOutSeconds;
            if (hintText != null) hintText.text = "";
            hintUntil = 0f;
            FadeBlind(1f, fadeOutSeconds);
            return;
        }
        Finish(true);
    }

    /// <summary>Ends the cinematic. bringBack is false when the player has already been moved, as after a respawn.</summary>
    private void Finish(bool bringBack)
    {
        phase = 0;
        cam.enabled = false;
        if (activeSet >= 0) setRoots[activeSet].SetActive(false);
        activeSet = -1;
        stage.SetActive(false);
        LeaveRoom(bringBack);
        // wherever the player is now, the view comes up from whatever darkness is left
        if (blindOn) FadeBlind(0f, fadeInSeconds);
        ShowIdle();
        Tell("_OnCinematicEnd");
    }

    private void Tell(string eventName)
    {
        if (listeners == null) return;
        for (int i = 0; i < listeners.Length; i++)
        {
            if (listeners[i] != null) listeners[i].SendCustomEvent(eventName);
        }
    }

    // ---- the black room ----

    /// <summary>True when the black room is switched on, was built, and there is a player to send to it.</summary>
    private bool RoomReady()
    {
        if (!useRoom || room == null || seatT == null || spotT == null) return false;
        return Utilities.IsValid(Networking.LocalPlayer);
    }

    /// <summary>
    /// Sends the local player to their own black room and puts the screen in it.
    /// Returns false when the room is switched off or was never built.
    /// </summary>
    private bool EnterRoom()
    {
        if (!RoomReady()) return false;
        VRCPlayerApi player = Networking.LocalPlayer;

        cameFromPos = player.GetPosition();
        cameFromRot = player.GetRotation();

        // A room of one's own. The room is not synced: each client moves its own copy to a
        // height picked from that client's player number, so two players never share one.
        int slot = player.playerId % RoomSlots;
        if (slot < 0) slot = 0;
        roomT.localPosition = roomHome + new Vector3(0f, slot * roomSpacing, 0f);
        room.SetActive(true);
        screenT.SetPositionAndRotation(spotT.position, spotT.rotation);

        player.SetVelocity(Vector3.zero);
        PinBlind(player, seatT.position);
        player.TeleportTo(seatT.position, seatT.rotation);
        inRoom = true;
        return true;
    }

    /// <summary>Puts the screen back, switches the room off and, if asked, brings the player back.</summary>
    private void LeaveRoom(bool bringBack)
    {
        if (!inRoom) return;
        inRoom = false;
        screenT.localPosition = screenHomePos;
        screenT.localRotation = screenHomeRot;

        VRCPlayerApi player = Networking.LocalPlayer;
        if (bringBack && Utilities.IsValid(player))
        {
            player.SetVelocity(Vector3.zero);
            if (returnPoint != null)
            {
                PinBlind(player, returnPoint.position);
                player.TeleportTo(returnPoint.position, returnPoint.rotation);
            }
            else
            {
                PinBlind(player, cameFromPos);
                player.TeleportTo(cameFromPos, cameFromRot);
            }
        }
        room.SetActive(false);
    }

    /// <summary>The player chose Respawn. They are at the world's spawn now, so stop and leave them there.</summary>
    public override void OnPlayerRespawn(VRCPlayerApi player)
    {
        if (phase == 0) return;
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        if (phase == 1)
        {
            phase = 0;
            FadeBlind(0f, fadeInSeconds);
            ShowIdle();
            return;
        }
        Finish(false);
    }

    /// <summary>True from the fade out until the cinematic is over: EwMotion leaves jump alone meanwhile, so it only skips.</summary>
    public bool _Busy()
    {
        return phase != 0;
    }

    /// <summary>Jump skips, on the second press. One stray press does not end the cinematic.</summary>
    public override void InputJump(bool value, UdonInputEventArgs args)
    {
        if (!value || phase != 2) return;
        if (Time.time <= skipArmedUntil)
        {
            _Skip();
            return;
        }
        skipArmedUntil = Time.time + SkipWindow;
        ShowHint("Press jump again to skip", SkipWindow);
    }

    // ---- the fade ----

    /// <summary>Takes the view to black (1) or back to clear (0) over the given seconds.</summary>
    private void FadeBlind(float to, float seconds)
    {
        if (blind == null) return;
        blindFrom = blindAlpha;
        blindTo = to;
        blindStart = Time.time;
        blindSpan = seconds;
        blindOn = true;
        blind.SetActive(true);
        MoveBlind();
        if (seconds <= 0f) SetBlind(to);
    }

    private void SetBlind(float alpha)
    {
        blindAlpha = alpha;
        if (blindMaterial != null) blindMaterial.color = new Color(0f, 0f, 0f, alpha);
    }

    private void MoveBlind()
    {
        if (Time.frameCount <= blindPinFrame)
        {
            blindT.position = blindPinPos;
            return;
        }
        VRCPlayerApi player = Networking.LocalPlayer;
        if (!Utilities.IsValid(player)) return;
        blindT.position = player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
    }

    /// <summary>
    /// Call just before a teleport. The head's reported place can be a frame late after a
    /// teleport, which would show one clear frame, so the fade waits at the place the head is
    /// about to have: as far above the new spot as it is above the old one.
    /// </summary>
    private void PinBlind(VRCPlayerApi player, Vector3 goingTo)
    {
        if (blind == null) return;
        Vector3 head = player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        blindPinPos = goingTo + (head - player.GetPosition());
        blindPinFrame = Time.frameCount + 2;
        blindT.position = blindPinPos;
    }

    /// <summary>The fade follows the head here, after VRChat has placed the head for this frame.</summary>
    public override void PostLateUpdate()
    {
        if (!blindOn) return;
        MoveBlind();
        float u = 1f;
        if (blindSpan > 0.0001f) u = Mathf.Clamp01((Time.time - blindStart) / blindSpan);
        float eased = u * u * (3f - 2f * u);
        SetBlind(Mathf.Lerp(blindFrom, blindTo, eased));
        if (u < 1f) return;
        if (blindTo <= 0f)
        {
            blind.SetActive(false);
            blindOn = false;
            return;
        }
        // Nothing should leave the view black. If no cinematic is running two seconds after
        // a fade to black ended, bring the view back up.
        if (phase == 0 && Time.time > blindStart + blindSpan + 2f) FadeBlind(0f, fadeInSeconds);
    }

    private void ShowHint(string words, float seconds)
    {
        if (hintText == null) return;
        hintText.text = words;
        hintUntil = Time.time + seconds;
    }

    private void ShowIdle()
    {
        int chosen = ChosenCut();
        fadeImage.color = new Color(0f, 0f, 0f, 1f);
        cardText.text = "EDENWARD";
        cardSubText.text = "Opening cinematic, blockout. Cut " + chosen.ToString() + ": " + cutName[chosen] + ", " + Clock(cutLength[chosen])
            + ". Use the pedestal to play.";
        speakerText.text = "";
        lineText.text = "";
        noteText.text = "";
        slateText.text = "";
        if (hintText != null) hintText.text = "";
        hintUntil = 0f;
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
        if (phase == 0) return;
        if (phase == 1)
        {
            // dark now: begin
            if (Time.time >= phaseEnd) Begin();
            return;
        }
        if (phase == 3 && Time.time >= phaseEnd)
        {
            Finish(true);
            return;
        }

        if (hintUntil > 0f && Time.time > hintUntil)
        {
            hintUntil = 0f;
            if (hintText != null) hintText.text = "";
        }
        if (pictureDone) return;                      // holding the last frame while the view goes to black

        float dt = Time.deltaTime;
        if (dt > 0.25f) dt = 0.25f;                   // a hitch does not swallow a shot
        clock += dt;

        // at the end of a range, carry on from the start of the cut's next range
        while (rangeIx < rangeCount && clock >= cutRanges[(rangeFirst + rangeIx) * 2 + 1])
        {
            float rangeStart = cutRanges[(rangeFirst + rangeIx) * 2];
            float rangeEnd = cutRanges[(rangeFirst + rangeIx) * 2 + 1];
            float over = clock - rangeEnd;
            playedBefore += rangeEnd - rangeStart;
            rangeIx++;
            if (rangeIx < rangeCount) clock = cutRanges[(rangeFirst + rangeIx) * 2] + over;
        }
        if (rangeIx >= rangeCount)
        {
            // The cut is over. Hold its last frame and leave; a skip that is already fading keeps fading.
            pictureDone = true;
            rangeIx = rangeCount - 1;
            clock = cutRanges[(rangeFirst + rangeIx) * 2 + 1];
            playedBefore -= clock - cutRanges[(rangeFirst + rangeIx) * 2];
            if (phase == 2) BeginLeave();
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
        Vector3 look = Vector3.Lerp(shotCam[i * 4 + 1], shotCam[i * 4 + 3], u);
        Vector3 pos;
        if (shotOrbit[i] != 0f)
        {
            // an orbit: the offset from the point looked at turns about Y as the shot runs
            Vector3 offset = Vector3.Lerp(shotCam[i * 4] - shotCam[i * 4 + 1], shotCam[i * 4 + 2] - shotCam[i * 4 + 3], u);
            pos = look + Quaternion.Euler(0f, shotOrbit[i] * u, 0f) * offset;
        }
        else pos = Vector3.Lerp(shotCam[i * 4], shotCam[i * 4 + 2], u);
        float amp = shotShake[i];
        if (amp > 0f)
        {
            // counted from the shot's start, so a shot shakes the same way wherever it sits on the timeline
            float ts = t - shotStart[i];
            pos = pos + new Vector3(amp * Mathf.Sin(ts * 37f), amp * Mathf.Sin(ts * 29f + 1.3f), amp * 0.5f * Mathf.Sin(ts * 23f + 2.1f));
        }
        camT.localPosition = pos;
        camT.localRotation = Quaternion.LookRotation(look - pos, Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Lerp(shotRoll[i * 2], shotRoll[i * 2 + 1], u));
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
            if (keyStill[c + 1] == 1)
            {
                // a step that changes nothing, such as an effect waiting at no size: set it once and leave it
                if (state == 3 && c == trackCursor[k]) continue;
                trackCursor[k] = c;
                trackState[k] = 3;
                Transform held = trackT[k];
                held.localPosition = keyPos[c];
                held.localRotation = Quaternion.Euler(keyRot[c]);
                held.localScale = keyScl[c];
                continue;
            }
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

        // ---- the slate: the shot, and the time within the cut ----
        float played = playedBefore + (t - cutRanges[(rangeFirst + rangeIx) * 2]);
        int second = Mathf.FloorToInt(played);
        if (second != shownSecond)
        {
            shownSecond = second;
            if (showSlate)
            {
                slateText.text = shotName[i] + "   " + Clock(played) + " / " + Clock(cutLength[cutIx]) + "\n" + shotSlate[i];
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
