//=============================================================================
// Haruka Software Storage.
// Timer.fs : A class that implements timer functionality.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Commons

//=============================================================================
// Import declaration

open System
open System.Threading
open System.Threading.Tasks

//=============================================================================
// interface definition

/// <summary>
///  A class that implements timer functionality.
/// </summary>
/// <remarks>
///  This class is not designed for instance reuse. 
///  Once the timer has been started via the Start method and
///  subsequently stopped via the `Stop` method,
///  it must not be restarted using the same instance.
///  Similarly, the Start method must not be called multiple times.
/// </remarks>
/// <example><code><![CDATA[
///  type CFoo( m_Timer : IHTimer<int> ) as this =
///      do
///          m_Timer.Start this.OnTimer 0
///      member private this.OnTimer ( v : int ) =
///          task {
///              printfn "OnTimer : %d" v
///              return v + 1
///          }
///
///  let t1 = HTimer<int>( 1000 )
///  let foo1 = CFoo( t1 )           // "OnTimer……" continues to be displayed every second.
///  ( t1 :> IHTimer<int> ).Stop()   // The output "OnTimer……" stops.
///
///  let t2 = HManualTimer<int>()
///  let foo2 = CFoo( t2 )
///  t2.Trigger()                    // "OnTimer……" is output each time the Trigger method is called.
/// ]]></code></example>
type IHTimer<'T> =

    /// <summary>
    ///  Start the timer.
    /// </summary>
    /// <param name="f">
    ///  A function called by a timer.
    /// </param>
    /// <param name="init">
    ///  Specify the values ​​to be passed as arguments to the callback function.
    /// </param>
    /// <remarks>
    ///  This function starts the timer and returns control immediately.
    ///  Callback functions are executed asynchronously.
    /// </remarks>
    abstract Start : f:( 'T -> Task<'T> ) -> init:'T -> unit

    /// <summary>
    ///  Stop the timer.
    /// </summary>
    /// <remarks>
    ///  When this function stops the timer, it returns control immediately,
    ///  without waiting for the callback function to finish.
    /// </remarks>
    abstract Stop : unit -> unit

//=============================================================================
// Class implementation

/// <summary>
///  Time class.
/// </summary>
/// <param name="msec">
///  Specify the wait time in milliseconds for repeated calls to the callback function.
/// </param>
type HTimer<'T>( msec : int64 ) =
    /// The timer object
    let m_Timer = new PeriodicTimer( TimeSpan.FromMilliseconds msec )

    //=========================================================================
    // Interface method
    interface IHTimer<'T> with

        // --------------------------------------------------------------------
        // Implementation of IHTimer.Start
        override _.Start ( f : 'T -> Task<'T> ) ( init : 'T ) : unit =
            task {
                let mutable n = init
                while! m_Timer.WaitForNextTickAsync() do
                    let! v = f n
                    n <- v
            }
            |> ignore
        
        // --------------------------------------------------------------------
        // Implementation of IHTimer.Start
        override _.Stop() : unit =
            m_Timer.Dispose()

/// <summary>
///  A timer class that invokes a callback function at requested moments, rather than at regular, fixed intervals.
/// </summary>
type HManualTimer<'T>() =

    /// Callback function
    let mutable m_Func : ( 'T -> Task<'T> ) voption = ValueNone

    /// Argument value of the callback function
    let mutable m_NextValue : 'T voption = ValueNone

    //=========================================================================
    // Interface method
    interface IHTimer<'T> with

        // --------------------------------------------------------------------
        // Implementation of IHTimer.Start
        override _.Start ( f : 'T -> Task<'T> ) ( init : 'T ) : unit =
            m_Func <- ValueSome f
            m_NextValue <- ValueSome init

        // --------------------------------------------------------------------
        // Implementation of IHTimer.Start
        override _.Stop() : unit =
            m_Func <- ValueNone

    //=========================================================================
    // Public method

    /// <summary>
    ///  Call a callback function.
    /// </summary>
    member _.Trigger() : Task<unit> =
        task {
            let! v = m_Func.Value m_NextValue.Value
            m_NextValue <- ValueSome v
        }
