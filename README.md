https://github.com/adtpdn/PlanetZoom

## 1. Introduction: The New Architecture

You have successfully refactored this project from a single, hard-coded controller into a powerful, dynamic, and reusable modular animation system.

Here are the core concepts:

- **The "Player" (`ModularTimelineController.cs`):** This is a generic "VCR." Its only job is to `Play()`, `Pause()`, `Stop()`, and `Scrub()` a given timeline. It knows *nothing* about capitals, planets, or terrain. It just executes a list of events.
- **The "Timeline" (`TimelineAsset.cs`):** This is a `ScriptableObject` that holds a `List<TimelineEvent>`. Think of it as the "VCR tape." Because it's a `ScriptableObject`, you can create and save reusable timelines right in your project assets (e.g., for a static intro cutscene).
- **The "Events" (`TimelineEvent.cs` children):** These are the individual "nodes" on the timeline. Each one is a small, reusable `ScriptableObject` that performs one action (e.g., `MoveTransformEvent`, `FadeScreenEvent`, `ToggleGameObjectEvent`).
- **The "Data" (`WorldLocations.json` & `LocationPin.cs`):** Your data is now fully external. The JSON file holds the "what" and "where," and the `LocationPin.cs` script attaches this data to a physical prefab in the scene.
- **The "Director" (`PlanetZoomController_Updated.cs`):** This is your main, high-level controller. Its job is to:
    1. Load the `WorldLocations.json` data.
    2. Spawn the `LocationPinPrefab`s onto the globe.
    3. Listen for mouse clicks on those pins.
    4. When a pin is clicked, **dynamically build a new timeline** (an in-memory `TimelineAsset`) by creating and adding `Move`, `Wait`, `Fade`, and `Toggle` events.
    5. Hand this new timeline to the "Player" (`ModularTimelineController`) and tell it to `Play()`.
    6. Handle UI button presses (Stop, Pause, etc.) by sending commands to the "Player."

## 2. Project File Structure Setup

Follow this structure exactly.

**Action Plan:**

1. **DELETE** these old files:
    - `Assets/Scripts/PlanetZoomController.cs`
    - `Assets/Scripts/TourGenerator.cs`
    - `Assets/StreamingAssets/LandmarkData.json`
    - `Assets/StreamingAssets/WorldCapitals.json` (if it exists)
    - `Assets/Scripts/Capitals/` (entire folder, if it exists)
2. **ADD** all the new files in the structure below.

```
Assets/
    ├── Prefabs/
    │   └── LocationPinPrefab.prefab  (You will create this)
    │
    ├── StreamingAssets/
    │   └── WorldLocations.json     (Add new JSON file here)
    │
    └── Scripts/
        │
        ├── FreecamController.cs
        ├── SettingsManager.cs
        ├── CoroutineUtils.cs
        ├── VoiceInputManager.cs
        │
        ├── PlanetZoomController_Updated.cs (This is your main "Director")
        │
        ├── Locations/
        │   └── LocationPin.cs          (Holds LocationData)
        │
        └── Timeline/
            │
            ├── ModularTimelineController.cs (The "Player")
            ├── TimelineAsset.cs             (The "Timeline" asset)
            ├── TimelineEvent.cs             (The "Event" base class)
            │
            └── Events/
                ├── FadeScreenEvent.cs
                ├── MoveTransformEvent.cs
                ├── PlayAnimationEvent.cs
                ├── PlayParticleEvent.cs
                ├── ToggleGameObjectEvent.cs
                └── WaitForDurationEvent.cs

```

## 3. Step-by-Step Scene Setup (for `0.unity`)

Here is how to set up your main scene from scratch with the new system.

### Step 1: Create the Core Objects

1. **`GameController`:**
    - Create an empty GameObject named `GameController`.
    - Add the `PlanetZoomController_Updated.cs` script to it.
    - Add the `ModularTimelineController.cs` script to it.
    - Add your `SettingsManager.cs` and `VoiceInputManager.cs` scripts to it.
    - Add an `Audio Source` component (for future use with sound events).
2. **`Planet`:**
    - Drag your `Planet.prefab` into the scene.
    - Ensure it has a `SphereCollider` component for raycasting.
3. **`FlatTerrain` (Placeholder):**
    - Create a `3D Object > Plane`. Name it `FlatTerrain`.
    - Position it somewhere out of view (e.g., at `0, -1000, 0`).
    - **Disable it by default** (uncheck the box in the Inspector). This is important.
4. **`Main Camera`:**
    - Ensure your `Main Camera` has the `FreecamController.cs` script on it (it's disabled by default).
    - Ensure it's tagged `MainCamera`.

### Step 2: Create the Canvas & UI Bindings

1. **`FadeScreenPanel` (CRITICAL):**
    - On your `Canvas`, create a `UI > Panel`. Name it `FadeScreenPanel`.
    - In its `Rect Transform`, set the anchors to **stretch-stretch** (the box in the bottom-right of the anchor preset panel). Set `Left`, `Top`, `Right`, and `Bottom` all to **0**.
    - In its `Image` component, set the `Color` to **Black**.
    - Add a **`CanvasGroup`** component to it.
    - Set the `CanvasGroup`'s **`Alpha` to 0** (so it's invisible).
    - Uncheck `Blocks Raycasts`.
2. **`LandmarkInfoPanel` & `ButtonPanel`:**
    - Ensure your existing `LandmarkInfoPanel` (with its text fields) and `ButtonPanel` (with the Play/Pause/Stop buttons) are set up as before.

### Step 3: Create the `LocationPinPrefab`

1. In the *Hierarchy*, create a `3D Object > Sphere`. Name it `LocationPin`.
2. Set its `Scale` to something small (e.g., `0.2, 0.2, 0.2`).
3. Remove its `SphereCollider`. Add a `BoxCollider` or a slightly larger `SphereCollider` to make it easier to click.
4. Add the `Assets/Scripts/Locations/LocationPin.cs` script to it.
5. Drag this `LocationPin` object from your Hierarchy into your `Assets/Prefabs/` folder to create a new prefab.
6. **Delete** the `LocationPin` from your scene. The controller will spawn them automatically.

### Step 4: Wire Everything in the Inspector

Select your `GameController` GameObject. You will now see two new scripts with empty fields. Drag and drop the following:

**On the `Planet Zoom Controller (Updated)` Component:**

- `Main Camera`: Drag your `Main Camera` object.
- `Planet`: Drag your `Planet` object.
- `Planet Collider`: Drag the `SphereCollider` component from your `Planet` object.
- `Zoom Scrubber`: Drag your `ZoomScrubber` Slider UI element.
- `Freecam Controller`: Drag the `FreecamController` component from your `Main Camera`.
- `Location Pin Prefab`: Drag your `Assets/Prefabs/LocationPinPrefab.prefab`.
- `Flat Terrain Object`: Drag your `FlatTerrain` object from the scene.
- `Landmark Info Panel`: Drag your `LandmarkInfoPanel` from the `Canvas`.
- `Landmark Name Text`: Drag the `TMP_Text` for the name.
- `Landmark Lat Text`: Drag the `TMP_Text` for the latitude.
- `Landmark Lon Text`: Drag the `TMP_Text` for the longitude.
- `Landmark Type Text`: Drag the `TMP_Text` for the location type.

**On the `Modular Timeline Controller` Component:**

- `Main Camera`: Drag your `Main Camera` object.
- `Planet Transform`: Drag your `Planet` object.
- `Fade Screen Group`: Drag the `CanvasGroup` component from your `FadeScreenPanel`.
- `Audio Source Binding`: Drag the `Audio Source` component from your `GameController`.

Your scene is now fully set up. When you press `Play`, the `PlanetZoomController` will load `WorldLocations.json` and automatically spawn your `LocationPinPrefab`s on the globe.

## 4. How to Use & Extend (The Modular Part)

This is where the new system's power shines.

### How It Works: The Dynamic Timeline

When you click a `LocationPin`:

1. `PlanetZoomController` gets the `LocationData` from that pin.
2. It creates a *new*, temporary `TimelineAsset` in memory.
3. It creates *new* instances of `MoveTransformEvent`, `WaitForDurationEvent`, `FadeScreenEvent`, etc.
4. It configures these events (e.g., "Move camera from *here* to *this pin's coordinates*").
5. It adds these events in order to the temporary timeline.
6. It assigns this timeline to the `ModularTimelineController` and calls `Play()`.

### Use Case 1: Creating a New Event Type (e.g., `PlaySoundEvent`)

Let's say you want an event that plays a sound effect.

1. **Create the Script:**
In `Assets/Scripts/Timeline/Events/`, create a new C# script named `PlaySoundEvent.cs`.
2. **Write the Code:**
    
    ```csharp
    using UnityEngine;
    
    [CreateAssetMenu(menuName = "Timeline/Events/Play Sound", fileName = "NewSoundEvent")]
    public class PlaySoundEvent : TimelineEvent
    {
        public AudioClip soundToPlay;
        public float volume = 1.0f;
    
        // This is the main logic for the event
        public override void Execute(ModularTimelineController controller)
        {
            if (soundToPlay != null && controller.audioSourceBinding != null)
            {
                // Use the AudioSource "binding" from the controller
                controller.audioSourceBinding.PlayOneShot(soundToPlay, volume);
            }
        }
    }
    
    ```
    
3. **You're Done.**
Now you can:
    - Right-click in the Project: `Create > Timeline > Events > Play Sound` to make a reusable sound event.
    - Add this event to any `TimelineAsset`.
    - Add it to the dynamic builder in `PlanetZoomController_Updated.cs`:
        
        ```csharp
        // ...inside PlayTourToLocation()...
        PlaySoundEvent zoomSound = ScriptableObject.CreateInstance<PlaySoundEvent>();
        zoomSound.soundToPlay = myZoomAudioClip; // (you'd need to add this field)
        tourAsset.Events.Add(zoomSound);
        // ...
        
        ```
        

### Use Case 2: Creating a Reusable, Static Timeline (e.g., Intro Cutscene)

Let's make a fixed intro sequence.

1. **Create the Timeline Asset:**
    - In your Project window, right-click: `Create > Timeline > New Timeline`.
    - Name this asset `IntroCutsceneTimeline`.
2. **Create the Event Assets:**
    - Right-click: `Create > Timeline > Events > Fade`. Name it `Event_Intro_FadeIn`. (Set its `Direction` to `FadeIn`).
    - Right-click: `Create > Timeline > Events > Move Transform`. Name it `Event_Intro_MoveCam`. (Set its `Start/End` positions for your intro).
    - Right-click: `Create > Timeline > Events > Wait`. Name it `Event_Intro_Wait`. (Set its `Duration` to 2 seconds).
3. **Assemble the Timeline:**
    - Select your `IntroCutsceneTimeline` asset.
    - In the Inspector, set `Events > Size` to **3**.
    - Drag your three event assets (`Event_Intro_FadeIn`, `Event_Intro_MoveCam`, `Event_Intro_Wait`) into the three new slots, in order.
4. **Play the Timeline:**
    - Create a new script, `IntroPlayer.cs`, on your `GameController`.
    
    ```csharp
      using UnityEngine;
    
      [RequireComponent(typeof(ModularTimelineController))]
      public class IntroPlayer : MonoBehaviour
      {
          public TimelineAsset introTimeline; // Drag IntroCutsceneTimeline here
          private ModularTimelineController timelineController;
    
          void Start()
          {
              timelineController = GetComponent<ModularTimelineController>();
    
              // Don't let the user click anything yet
              var planetController = GetComponent<PlanetZoomController_Updated>();
              if(planetController != null) planetController.enabled = false; 
    
              // Play the intro
              timelineController.timelineAsset = introTimeline;
              timelineController.OnTimelineComplete += OnIntroDone;
              timelineController.Play();
          }
    
          void OnIntroDone()
          {
              // Re-enable the main controller so the user can click
              var planetController = GetComponent<PlanetZoomController_Updated>();
              if(planetController != null) planetController.enabled = true;
    
              timelineController.OnTimelineComplete -= OnIntroDone;
          }
      }
    
    ```
    
    - Drag your `IntroCutsceneTimeline` asset into the `Intro Player` script's public field.

You have now created a completely separate, reusable animation sequence using the *exact same* modular components.