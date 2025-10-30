using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;

// --- 1. Coroutine Handle for Cancellation and Return Values ---

/// <summary>
/// A handle to a coroutine, allowing for cooperative cancellation
/// and retrieving a result.
/// </summary>
public class CoroutineHandle
{
    /// <summary>
    /// The raw Coroutine object.
    /// </summary>
    public Coroutine Coroutine { get; internal set; }
    
    /// <summary>
    /// The Coroutine itself should check this flag and exit early if true.
    /// </summary>
    public bool IsCancelled { get; private set; }
    
    /// <summary>
    /// Set to true by the coroutine when it has finished execution.
    /// </summary>
    public bool IsDone { get; internal set; }
    
    /// <summary>
    /// The untyped result of the coroutine.
    /// </summary>
    public object Result { get; internal set; }

    /// <summary>
    /// Triggers cooperative cancellation.
    /// </summary>
    public void Cancel()
    {
        IsCancelled = true;
    }
}

/// <summary>
/// A typed version of CoroutineHandle for a specific result type.
/// </summary>
public class CoroutineHandle<T> : CoroutineHandle
{
    /// <summary>
    /// The typed result, set by the coroutine.
    /// </summary>
    public new T Result
    {
        get => (base.Result == null) ? default(T) : (T)base.Result;
        internal set => base.Result = value;
    }
}


// --- 2. Static Utility Class ---

/// <summary>
/// A static library of enhanced coroutine functions for cancellation,
/// return values, sequencing, and parallel execution.
/// </summary>
public static class CoroutineUtils
{
    // --- Basic Start/Stop ---

    /// <summary>
    /// Starts a coroutine. (Syntactic sugar).
    /// </summary>
    public static Coroutine Run(MonoBehaviour owner, IEnumerator routine)
    {
        return owner.StartCoroutine(routine);
    }

    /// <summary>
    /// Forcibly stops a running coroutine.
    /// </summary>
    public static void Cancel(MonoBehaviour owner, Coroutine coroutine)
    {
        if (owner != null && coroutine != null)
        {
            owner.StopCoroutine(coroutine);
        }
    }

    // --- Return Value ---

    /// <summary>
    /// Runs a coroutine that can be cancelled and return a value.
    /// </summary>
    /// <example>
    /// CoroutineHandle<int> handle = CoroutineUtils.Run<int>(this, MyCoroutine);
    /// yield return new WaitUntil(() => handle.IsDone);
    /// int result = handle.Result;
    /// 
    /// private IEnumerator MyCoroutine(CoroutineHandle<int> handle)
    /// {
    ///     yield return new WaitForSeconds(1.0f);
    ///     if (handle.IsCancelled) yield break;
    ///     handle.Result = 123;
    ///     handle.IsDone = true;
    /// }
    /// </example>
    public static CoroutineHandle<T> Run<T>(MonoBehaviour owner, Func<CoroutineHandle<T>, IEnumerator> routineFactory)
    {
        var handle = new CoroutineHandle<T>();
        handle.Coroutine = owner.StartCoroutine(routineFactory(handle));
        return handle;
    }

    // --- Sequence (Sequential) ---

    /// <summary>
    /// Runs a series of coroutines one after another.
    /// </summary>
    /// <param name="owner">The MonoBehaviour to run the coroutines on.</param>
    /// <param name="routines">The coroutines to run in order.</param>
    /// <returns>A Coroutine that represents the entire sequence.</returns>
    public static Coroutine Sequence(MonoBehaviour owner, params IEnumerator[] routines)
    {
        return owner.StartCoroutine(SequenceWrapper(owner, routines));
    }

    private static IEnumerator SequenceWrapper(MonoBehaviour owner, IEnumerable<IEnumerator> routines)
    {
        foreach (var routine in routines)
        {
            yield return owner.StartCoroutine(routine);
        }
    }

    // --- WhenAll (Concurrent/Parallel) ---

    /// <summary>
    /// Runs multiple coroutines concurrently and waits for all to finish.
    /// The total time taken will be that of the longest coroutine.
    /// </summary>
    /// <param name="owner">The MonoBehaviour to run the coroutines on.</param>
    /// <param name="routines">The coroutines to run concurrently.</param>
    /// <returns>A Coroutine that finishes when all provided coroutines are done.</returns>
    public static Coroutine WhenAll(MonoBehaviour owner, params IEnumerator[] routines)
    {
        return owner.StartCoroutine(WhenAllWrapper(owner, routines));
    }

    private static IEnumerator WhenAllWrapper(MonoBehaviour owner, IEnumerable<IEnumerator> routines)
    {
        var runningCoroutines = new List<Coroutine>();
        foreach (var routine in routines)
        {
            runningCoroutines.Add(owner.StartCoroutine(routine));
        }

        // Yielding each one in sequence *waits* for them.
        // Since they were all *started* before the first yield,
        // they are all running in parallel.
        foreach (var coroutine in runningCoroutines)
        {
            yield return coroutine;
        }
    }
}
