//=============================================================================
// Haruka Software Storage.
// TimerTest.fs : Test cases for IHTimer class.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.Commons

//=============================================================================
// Import declaration

open System
open System.Threading
open System.Threading.Tasks

open Xunit

open Haruka.Commons
open Haruka.Test

//=============================================================================
// Class implementation

type TimerTest() =

    let timeout = TimeSpan.FromSeconds( 5.0 )

    [<Theory>]
    [<InlineData( -1L )>]
    [<InlineData( 1L )>]
    [<InlineData( 4294967294L )>]
    member _.HTimer_Constructor_ValidPeriod_001( msec : int64 ) =
        let timer = HTimer< int >( msec )
        ( timer :> IHTimer< int > ).Stop()

    [<Theory>]
    [<InlineData( -9223372036854775808L )>]
    [<InlineData( -2L )>]
    [<InlineData( 0L )>]
    [<InlineData( 4294967295L )>]
    [<InlineData( 9223372036854775807L )>]
    member _.HTimer_Constructor_InvalidPeriod_001( msec : int64 ) =
        Assert.Throws< ArgumentOutOfRangeException >( fun () ->
            HTimer< int >( msec ) :> obj
        ) |> ignore

    [<Fact>]
    member _.HTimer_Start_001() =
        task {
            let timer = HTimer< int >( 1 )
            let timerInterface = timer :> IHTimer< int >
            let received = ResizeArray< int >()
            let completed = TaskCompletionSource< int[] >( TaskCreationOptions.RunContinuationsAsynchronously )

            let onTimerFunc ( value : int ) : Task<int> = 
                task {
                    received.Add( value )
                    if received.Count = 2 then
                        completed.TrySetResult( received.ToArray() ) |> ignore
                    return value + 1
                }
            timerInterface.Start onTimerFunc 10

            try
                let! actual = completed.Task.WaitAsync( timeout )
                Assert.True(( actual = [| 10; 11 |] ))
            finally
                timerInterface.Stop()
        }

    [<Fact>]
    member _.HTimer_Stop_001() =
        task {
            let timer = HTimer< int >( 1 )
            let timerInterface = timer :> IHTimer< int >
            let callbackStarted = TaskCompletionSource< int >( TaskCreationOptions.RunContinuationsAsynchronously )
            let releaseCallback = TaskCompletionSource< unit >( TaskCreationOptions.RunContinuationsAsynchronously )
            let mutable callbackCount = 0

            let onTimerFunc ( value : int ) : Task<int> = 
                task {
                    callbackCount <- callbackCount + 1
                    if callbackCount = 1 then
                        callbackStarted.TrySetResult( value ) |> ignore
                        do! releaseCallback.Task
                    return value + 1
                }
            timerInterface.Start onTimerFunc 10

            try
                let! _ = callbackStarted.Task.WaitAsync( timeout )
                timerInterface.Stop()
                releaseCallback.TrySetResult( () ) |> ignore
                do! Task.Delay 10
                Assert.True(( callbackCount = 1 ))
            finally
                timerInterface.Stop()
                releaseCallback.TrySetResult( () ) |> ignore
        }

    [<Theory>]
    [<InlineData( 0 )>]
    [<InlineData( 10 )>]
    [<InlineData( -1 )>]
    member _.HManualTimer_Start_Trigger_001( init : int ) =
        task {
            let timer = HManualTimer< int >()
            let timerInterface = timer :> IHTimer< int >
            let received = ResizeArray< int >()

            let onTimerFunc ( value : int ) : Task<int> = 
                task {
                    received.Add value
                    return value + 1
                }
            timerInterface.Start onTimerFunc init

            do! timer.Trigger()
            do! timer.Trigger()
            Assert.True(( received.ToArray() = [| init; init + 1 |] ))
        }

    [<Fact>]
    member _.HManualTimer_Trigger_BeforeStart_001() =
        task {
            let timer = HManualTimer< int >()
            let! ex =
                Assert.ThrowsAsync< InvalidOperationException >( fun () ->
                    timer.Trigger() :> Task
                )
            Assert.NotNull( ex )
        }

    [<Theory>]
    [<InlineData( false )>]
    [<InlineData( true )>]
    member _.HManualTimer_Stop_001( started : bool ) =
        task {
            let timer = HManualTimer< int >()
            let timerInterface = timer :> IHTimer< int >
            let mutable callbackCount = 0

            let onTimerFunc ( value : int ) : Task<int> =
                task {
                    callbackCount <- callbackCount + 1
                    return value
                }
            if started then
                timerInterface.Start onTimerFunc 10
            timerInterface.Stop()

            let! ex =
                Assert.ThrowsAsync< InvalidOperationException >( fun () ->
                    timer.Trigger() :> Task
                )
            Assert.NotNull( ex )
            Assert.True(( callbackCount = 0 ))
        }

    [<Fact>]
    member _.HManualTimer_Trigger_CallbackException_001() =
        task {
            let timer = HManualTimer< int >()
            let timerInterface = timer :> IHTimer< int >
            let mutable callbackCount = 0
            let mutable receivedAfterException = -1

            let onTimerFunc ( value : int ) : Task<int> =
                task {
                    callbackCount <- callbackCount + 1
                    if callbackCount = 1 then
                        raise ( InvalidOperationException( "callback failed" ) )
                    receivedAfterException <- value
                    return value
                }
            timerInterface.Start onTimerFunc 10

            let! ex =
                Assert.ThrowsAsync< InvalidOperationException >( fun () ->
                    timer.Trigger() :> Task
                )
            Assert.Equal( "callback failed", ex.Message )

            do! timer.Trigger()
            Assert.True(( receivedAfterException = 10 ))
            Assert.True(( callbackCount = 2 ))
        }

