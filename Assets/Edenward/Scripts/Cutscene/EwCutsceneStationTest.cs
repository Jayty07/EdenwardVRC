// Edenward - cutscene station test (design document, section 13, "Acted cutscenes").
//
// This is the milestone 1 test of the method dance worlds use: the world seats the
// player in a station whose Animator Controller plays a humanoid clip on the avatar.
// It answers the two open questions in the design document:
//   1. What does a VR player and a desktop player see while their body acts?
//   2. Does tracking come back cleanly afterwards?
//
// Setup is in the README. In short: one object with a collider, a VRC Station and
// this script. Interact with it to start. Jump skips the scene.

using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon.Common;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwCutsceneStationTest : UdonSharpBehaviour
{
    [Tooltip("The VRC Station on this same object.")]
    public VRCStation station;
    [Tooltip("How long the scene holds the player, in seconds. Use the length of the test clip.")]
    public float sceneSeconds = 10f;
    [Tooltip("How often the view and the head bone are compared, in seconds.")]
    public float sampleEvery = 0.5f;
    public UnityEngine.UI.Text output;

    private VRCPlayerApi local;
    private bool running;
    private bool waitingForAfter;
    private float startTime;
    private float endDue;
    private int runNumber;
    private Vector3 markPosition;

    private float gapSum;
    private float gapMax;
    private int gapCount;
    private float headLowest;
    private float viewLowest;
    private float driftMax;
    private string log;

    void Start()
    {
        local = Networking.LocalPlayer;
        if (station == null)
        {
            station = (VRCStation)GetComponent(typeof(VRCStation));
        }
        _Show("Cutscene station test. Interact to start, jump to skip.");
    }

    public override void Interact()
    {
        _Begin();
    }

    public void _Begin()
    {
        if (running || waitingForAfter) return;
        if (!Utilities.IsValid(local) || station == null)
        {
            _Show("No local player or no station is assigned.");
            return;
        }

        runNumber = runNumber + 1;
        log = "Run " + runNumber + ", " + (local.IsUserInVR() ? "VR" : "desktop") + "\n";
        log = log + "Station: seated " + station.seated
            + ", exit disabled " + station.disableStationExit
            + ", immobilised " + (station.PlayerMobility == VRCStation.Mobility.Immobilize) + "\n";

        // An avatar with no humanoid hips cannot play a clip. In the game that player
        // gets the scene without the performance (section 13).
        Vector3 hips = local.GetBonePosition(HumanBodyBones.Hips);
        if (hips == Vector3.zero)
        {
            log = log + "This avatar has no humanoid hips, so it cannot play the clip. Nothing was started.\n";
            _Show(log);
            return;
        }

        Transform mark = station.stationEnterPlayerLocation;
        if (mark == null) mark = transform;
        markPosition = mark.position;

        gapSum = 0f;
        gapMax = 0f;
        gapCount = 0;
        headLowest = 999f;
        viewLowest = 999f;
        driftMax = 0f;

        running = true;
        startTime = Time.time;
        endDue = startTime + sceneSeconds;
        station.UseStation(local);

        SendCustomEventDelayedSeconds(nameof(_Sample), sampleEvery);
        SendCustomEventDelayedSeconds(nameof(_EndTimer), sceneSeconds);
        _Show(log + "Running...");
    }

    public override void OnStationEntered(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        if (running)
        {
            log = log + "Entered the station " + (Time.time - startTime).ToString("F2") + " s after the request.\n";
        }
    }

    public override void OnStationExited(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        if (running)
        {
            // something other than this script took the player out
            log = log + "The player left the station early, at " + (Time.time - startTime).ToString("F2") + " s.\n";
            _Finish();
        }
    }

    public override void InputJump(bool value, UdonInputEventArgs args)
    {
        if (!value || !running) return;
        log = log + "Skipped with jump at " + (Time.time - startTime).ToString("F2") + " s.\n";
        _End();
    }

    public void _EndTimer()
    {
        if (!running) return;
        if (Time.time + 0.05f < endDue) return;   // a timer left over from an earlier run
        log = log + "The clip ran its full " + sceneSeconds.ToString("F1") + " s.\n";
        _End();
    }

    public void _Sample()
    {
        if (!running) return;

        Vector3 view = local.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        Vector3 head = local.GetBonePosition(HumanBodyBones.Head);
        float gap = Vector3.Distance(view, head);
        gapSum = gapSum + gap;
        gapCount = gapCount + 1;
        if (gap > gapMax) gapMax = gap;

        float headHeight = head.y - markPosition.y;
        float viewHeight = view.y - markPosition.y;
        if (headHeight < headLowest) headLowest = headHeight;
        if (viewHeight < viewLowest) viewLowest = viewHeight;

        Vector3 root = local.GetPosition();
        float dx = root.x - markPosition.x;
        float dz = root.z - markPosition.z;
        float drift = Mathf.Sqrt(dx * dx + dz * dz);
        if (drift > driftMax) driftMax = drift;

        SendCustomEventDelayedSeconds(nameof(_Sample), sampleEvery);
    }

    private void _End()
    {
        if (!running) return;
        running = false;
        station.ExitStation(local);
        _Finish();
    }

    private void _Finish()
    {
        running = false;
        waitingForAfter = true;
        SendCustomEventDelayedSeconds(nameof(_After), 1f);
    }

    public void _After()
    {
        if (!waitingForAfter) return;
        waitingForAfter = false;

        if (gapCount > 0)
        {
            float gapAverage = gapSum / gapCount;
            log = log + "During the clip the view was " + gapAverage.ToString("F2") + " m from the head bone on average, "
                + gapMax.ToString("F2") + " m at most.\n";
            if (gapMax < 0.2f)
            {
                log = log + "-> The view rode the animated head.\n";
            }
            else
            {
                log = log + "-> The view stayed with the player's own head while the body acted.\n";
            }
            log = log + "Lowest head bone: " + headLowest.ToString("F2") + " m above the mark. Lowest view: "
                + viewLowest.ToString("F2") + " m above the mark.\n";
            log = log + "The player's position moved " + driftMax.ToString("F2") + " m from the mark at most.\n";
        }
        else
        {
            log = log + "No samples were taken. The scene ended before the first one.\n";
        }

        Vector3 view = local.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        Vector3 head = local.GetBonePosition(HumanBodyBones.Head);
        float after = Vector3.Distance(view, head);
        log = log + "One second after the exit the view was " + after.ToString("F2") + " m from the head bone.\n";
        if (after < 0.2f)
        {
            log = log + "-> Tracking came back.\n";
        }
        else
        {
            log = log + "-> Tracking did NOT come back cleanly. Note the avatar and what you saw.\n";
        }

        _Show(log);
    }

    private void _Show(string text)
    {
        Debug.Log("[EwCutsceneStationTest] " + text);
        if (output != null)
        {
            output.text = text;
        }
    }
}
