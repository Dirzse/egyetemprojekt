using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Plays an idle clip on a preview model (no Animator Controller needed) and, after a delay, a one-shot clip (the emote).
// repeat: the idle clip plays again while it waits for the emote (off: it plays only once and holds its last pose).
// fullCircle: the round (idle, emote, pause, idle ...) starts over by itself (off: it runs once and stops).
// Both clips are driven by hand (speed 0), so the order never depends on how the clips are imported.
[RequireComponent(typeof(Animator))]
public class CharacterPreviewAnimator : MonoBehaviour
{
    enum State { Idle, Emote, Pause, Done }

    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable idlePlayable;
    AnimationClipPlayable emotePlayable;
    AnimationClip idle, emote;
    float delay = 3f, fade = 0.25f, pause;
    bool finishIdle, repeat, fullCircle;

    State state;
    float idleTime, emoteTime, elapsed, stateTimer, emoteWeight;
    bool emoteShownWhenDone, idleEverFinished;

    // finishIdle: the idle clip plays to its end before the emote (weapon animations), the delay counts from its end. Off: the delay counts from the start, whatever the idle is doing.
    // pauseAfterEmote > 0: the character stands still in the last pose of the emote for that long before the next round.
    public void Play(AnimationClip idleClip, AnimationClip emoteClip, float emoteDelay, float fadeTime, bool finishIdleFirst,
                     bool repeatIdle, bool fullCircleEmote, float pauseAfterEmote)
    {
        DestroyGraph();
        idle = idleClip;
        emote = emoteClip;
        finishIdle = finishIdleFirst;
        repeat = repeatIdle;
        fullCircle = fullCircleEmote;
        pause = Mathf.Max(0f, pauseAfterEmote);
        delay = Mathf.Max(0f, emoteDelay);
        fade = Mathf.Max(0.01f, fadeTime);
        StartRound();

        // Without an idle clip the model stays in its bind pose (T-pose)
        if (idle == null) return;

        Animator animator = GetComponent<Animator>();
        graph = PlayableGraph.Create("CharacterPreview");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Animation", animator);

        mixer = AnimationMixerPlayable.Create(graph, emote != null ? 2 : 1);
        idlePlayable = AnimationClipPlayable.Create(graph, idle);
        idlePlayable.SetSpeed(0.0);
        graph.Connect(idlePlayable, 0, mixer, 0);
        mixer.SetInputWeight(0, 1f);
        if (emote != null)
        {
            emotePlayable = AnimationClipPlayable.Create(graph, emote);
            emotePlayable.SetSpeed(0.0);
            graph.Connect(emotePlayable, 0, mixer, 1);
            mixer.SetInputWeight(1, 0f);
        }

        output.SetSourcePlayable(mixer);
        if (isActiveAndEnabled) graph.Play();
    }

    void StartRound()
    {
        state = State.Idle;
        idleTime = 0f;
        emoteTime = 0f;
        elapsed = 0f;
        stateTimer = 0f;
        emoteWeight = 0f;
        emoteShownWhenDone = false;
        idleEverFinished = false;
    }

    void OnEnable()
    {
        if (!graph.IsValid()) return;
        StartRound();
        graph.Play();
    }

    void OnDisable()
    {
        if (graph.IsValid()) graph.Stop();
    }

    void OnDestroy()
    {
        DestroyGraph();
    }

    void DestroyGraph()
    {
        if (graph.IsValid()) graph.Destroy();
    }

    void Update()
    {
        if (!graph.IsValid()) return;
        float dt = Time.deltaTime;
        float idleEnd = Mathf.Max(0.01f, idle.length - 0.001f);

        if (state == State.Idle)
        {
            idleTime += dt;
            bool reachedEnd = idleTime >= idleEnd;
            if (reachedEnd) idleEverFinished = true;

            // Weapons wait after the idle clip ended, fists wait from the start of the round
            if (!finishIdle || idleEverFinished) elapsed += dt;
            bool ready = emote != null && elapsed >= delay;
            if (reachedEnd) idleTime = repeat && !ready ? idleTime - idleEnd : idleEnd;

            if (ready && (!finishIdle || idleEverFinished))
            {
                state = State.Emote;
                emoteTime = 0f;
            }
        }
        else if (state == State.Emote)
        {
            emoteTime += dt;
            float emoteEnd = Mathf.Max(0.01f, emote.length - 0.001f);
            if (pause > 0f)
            {
                if (emoteTime >= emoteEnd)
                {
                    emoteTime = emoteEnd;
                    stateTimer = 0f;
                    state = fullCircle ? State.Pause : State.Done;
                    emoteShownWhenDone = true;
                }
            }
            else if (emoteTime >= emote.length - fade)
            {
                // Back to the idle, which plays from the start
                idleTime = 0f;
                elapsed = 0f;
                idleEverFinished = false;
                if (fullCircle) state = State.Idle;
                else { state = State.Done; emoteShownWhenDone = false; }
            }
        }
        else if (state == State.Pause)
        {
            stateTimer += dt;
            if (stateTimer >= pause) StartRound();
        }

        bool showEmote = state == State.Emote || state == State.Pause || (state == State.Done && emoteShownWhenDone);
        emoteWeight = Mathf.MoveTowards(emoteWeight, showEmote ? 1f : 0f, dt / fade);

        idlePlayable.SetTime(idleTime);
        mixer.SetInputWeight(0, 1f - emoteWeight);
        if (emote != null)
        {
            emotePlayable.SetTime(emoteTime);
            mixer.SetInputWeight(1, emoteWeight);
        }
    }
}
