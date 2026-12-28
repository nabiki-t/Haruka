//=============================================================================
// Haruka Software Storage.
// VHDXLogManager.fs : Defines VhdxLogManager class.
// VHDXLogManager class implement VHDX file block device functionality.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Media.VhdxUtil

//=============================================================================
// Import declaration

open System
open System.Threading.Tasks
open System.Collections.Generic

open Haruka.Constants
open Haruka.Commons

//=============================================================================
// Type definitions

/// Recort type that holds the change differences output to the log.
[<NoComparison>]
type private PendingLogEntry = {
    // Update data
    Updates : struct( SEC4K_T * PooledBuffer )[];

    // File size.
    RequiredFileSize : uint64;
}

//=============================================================================
// Class implementation

/// <summary>
///  Manage log and header for VHDX file.
/// </summary>
/// <param name="m_LUN">
///  The LUN of the LU that accesses the VHDX file.
/// </param>
/// <param name="m_FA">
///  The FileAccessor object to read or write the VHDX file.
/// </param>
/// <param name="m_ImmHeader">
///  Header items the will not be changed in the future.
/// </param>
/// <param name="loadedVarHeader">
///  Header items whose values change with updates.
/// </param>
type VhdxLogManager (
        m_LUN : LUN_T,
        m_FA : FileAccessor,
        m_ImmHeader : VhdxHeader,
        loadedVarHeader : VhdxMutableHeader
    ) =

    /// Hash value identify this instance
    let m_ObjID = objidx_me.NewID()

    /// Latest header values
    let mutable m_VarHeader = {
        loadedVarHeader with
            LogGuid = Guid.Empty;
            SequenceNumber = loadedVarHeader.SequenceNumber + 1UL;  // Set the value to be used next in SequenceNumber in advance.
    }

    /// Log sequence numer to be used next.
    let mutable m_NextLogSequenceNumber = Random.Shared.NextInt64( 100000000L, 0x3FFFFFFFFFFFFFFFL ) |> uint64

    /// following log output position. Byte position within the log buffer.
    let mutable m_NextLogWriteOffset = 0u

    /// log output content. Used for flushing.
    let m_PendingEntries = ResizeArray<PendingLogEntry>()

    /// Byte length of the log buffer.
    let m_LogLength =
        if m_ImmHeader.LogLength < 0x100000u then
            raise <| VhdxMediaException( "The log area is too small." )
        if ( m_ImmHeader.LogLength % 0x100000u ) <> 0u then
            raise <| VhdxMediaException( "The log area length is not a multiple of 1MB." )
        m_ImmHeader.LogLength

    /// Log message information
    /// ( This refers to a log that outputs operational status; it is not an update log for VHDX files. )
    let m_LogInfo = struct( m_ObjID, ValueNone, ValueNone, ValueSome m_LUN )

    do
        HLogger.Trace( LogID.I_OBJ_INSTANCE_CREATED, fun g ->
            g.Gen2( m_LogInfo, "VhdxLogManager", m_FA.FileName )
        )

    //=========================================================================
    // property

    /// property of m_VarHeader
    member _.VarHeader = m_VarHeader

    //=========================================================================
    // Public method

    /// <summary>
    ///  If there are unresolved logs, perform log replay.
    /// </summary>
    /// <param name="structures">
    ///  VHDX structure data for the VHDX file.
    /// </param>
    /// <returns>
    ///  Updated VHDX structure data.
    /// </returns>
    member _.FlushUnresolvedLogs ( structures : VhdxStructures ) : Task<VhdxStructures> =
        task {
            if structures.Log.IsEmpty |> not then
                let! h = VhdxChecker.FlushLog m_FA structures
                m_VarHeader <- h
                return {
                    structures with
                        LoadedVarHeader = h;
                        Log = List.empty;
                }
            else
                return structures
        }

    /// Update DataWriteGuid value
    member _.UpdateDataWriteGuid() : Task =
        task {
            HLogger.Trace( LogID.V_TRACE, fun g -> g.Gen1( m_LogInfo, "VhdxLogManager.UpdateDataWriteGuid" ) )
            let newhd = {
                m_VarHeader with
                    DataWriteGuid = Guid.NewGuid()
            }
            let! wverhd = VhdxCommons.UpdateHeader m_FA m_ImmHeader newhd
            m_VarHeader <- wverhd
        }

    /// <summary>
    ///  Set an appropriate value for sector bitmaps that are not referenced.
    /// </summary>
    /// <param name="structures">
    ///  VHDX structures data. The value of BAT is updated.
    /// </param>
    member _.ClearUnreferencedSB ( structures : VhdxStructures ) : Task =
        task {
            let d = Dictionary< SEC4K_T, ArraySegment<byte> >()
            VhdxWriter.ClearUnreferencedSB structures d
            if d.Count > 0 then
                let updated4KSecsForSB =
                    d
                    |> Seq.map ( fun itr -> struct( itr.Key, itr.Value ) )
                    |> Seq.toArray
                let! h = VhdxWriter.WriteUpdatedSB m_FA structures m_VarHeader updated4KSecsForSB
                m_VarHeader <- h
        }

    /// <summary>
    ///  Update the BAT entry to reflect the changes in the media.
    /// </summary>
    /// <param name="structures">
    ///  The VHDX structures data.
    /// </param>
    /// <param name="sec4Ks">
    ///  An array of 4K sector numbers indicating the updated range.
    /// </param>
    /// <param name="requiredFileSizeAfterCommit">
    ///  File size after update.
    /// </param>
    member this.UpdateBATEntries ( structures : VhdxStructures ) ( sec4Ks : SEC4K_T[] ) ( requiredFileSizeAfterCommit : uint64 ) : Task =
        task {
            HLogger.Trace( LogID.V_TRACE, fun g ->
                let msg = sprintf "VhdxLogManager.UpdateBATEntries( sec4Ks.Length=%d, requiredFileSizeAfterCommit=%d )" sec4Ks.Length requiredFileSizeAfterCommit
                g.Gen1( m_LogInfo, msg )
            )
            if ( int64 requiredFileSizeAfterCommit ) < 0L then
                raise <| VhdxMediaException( sprintf "The required file size is excessive. Size=%d" requiredFileSizeAfterCommit )

            let sec4KsCnt = uint32 sec4Ks.Length
            let bat4k = structures.BAT.BATRegionOffset / 4096UL
            let bat4kCnt = structures.BAT.BATRegionLength / 4096u |> uint64
            for sectorNumber in sec4Ks do
                let sectorNumber64 = uint64 sectorNumber
                if sectorNumber64 < bat4k || bat4k + bat4kCnt <= sectorNumber64 then
                    raise <| VhdxMediaException( "Out of range 4K sector number." )

            let ps = PseudoSeqCond< uint32 >( 0u, (>) sec4KsCnt )
            for index in ps do
                // At least two 4K sectors are required to output logs.
                if m_LogLength - m_NextLogWriteOffset < 8192u then
                    do! this.Flush()

                // Calculate the number of entries that can be output from the current log output position.
                let count = 
                    VhdxCorrupter.Max4KSectorCountFromLogCapacity ( m_LogLength - m_NextLogWriteOffset )
                    |> min ( sec4KsCnt - index )

                let updates =
                    Array.init< struct( SEC4K_T * PooledBuffer ) >( int count ) ( fun i ->
                        let sectorNumber = sec4Ks.[ int index + i ]
                        let data = PooledBuffer.RentAndInit 4096
                        VhdxWriter.CreateBATEntryTableFrom4KSectorNumber structures.BAT sectorNumber data.Array
                        struct ( sectorNumber, data )
                    )

                // Output log entries.
                do! this.WriteLogEntries structures updates requiredFileSizeAfterCommit
                ps.Next ( index + count )

            // Update file size
            do! m_FA.SetFileSize requiredFileSizeAfterCommit
        }

    /// <summary>
    ///  Reflect the file size changes in the media.
    /// </summary>
    /// <param name="structures">
    ///  The VHDX structures data.
    /// </param>
    /// <param name="requiredFileSizeAfterCommit">
    ///  File size after update.
    /// </param>
    member this.UpdateFileSize ( structures : VhdxStructures ) ( requiredFileSizeAfterCommit : uint64 ) : Task =
        task {
            HLogger.Trace( LogID.V_TRACE, fun g ->
                let msg = sprintf "VhdxLogManager.UpdateFileSize( requiredFileSizeAfterCommit=%d )" requiredFileSizeAfterCommit
                g.Gen1( m_LogInfo, msg )
            )
            if ( int64 requiredFileSizeAfterCommit ) < 0L then
                raise <| VhdxMediaException( sprintf "The required file size is excessive. Size=%d" requiredFileSizeAfterCommit )

            // One 4K sector is required to output a log entry consisting solely of an entry header.
            if m_LogLength - m_NextLogWriteOffset < 4096u then
                do! this.Flush()

            // Output log entries.
            do! this.WriteLogEntries structures [||] requiredFileSizeAfterCommit

            // Update file size
            do! m_FA.SetFileSize requiredFileSizeAfterCommit
        }

    /// <summary>
    ///  The VHDX structures data update is reflected in the media.
    /// </summary>
    /// <param name="structures">
    ///  The VHDX structures data.
    /// </param>
    /// <param name="sec4Ks">
    ///  An array of 4K sector numbers indicating the updated range.
    /// </param>
    member this.UpdateGenericStructesData ( structures : VhdxStructures ) ( sec4Ks : struct( SEC4K_T * ArraySegment<byte> )[] ) : Task =
        task {
            HLogger.Trace( LogID.V_TRACE, fun g ->
                let msg = sprintf "VhdxLogManager.UpdateBATEntries( sec4Ks.Length=%d )" sec4Ks.Length
                g.Gen1( m_LogInfo, msg )
            )

            let requiredFileSizeAfterCommit = m_FA.FileSize
            sec4Ks
            |> Array.iter ( fun struct( s, v ) -> 
                if uint64 s >= ( requiredFileSizeAfterCommit / 4096UL ) then
                    raise <| VhdxMediaException( sprintf "Out of range 4K sector number. 4K sector=%d" ( uint64 s ) )
                if v.Count <> 4096 then
                    raise <| VhdxMediaException( sprintf "Unexpected update data length. Length=%d" v.Count )
            )
            let sec4KsCnt = uint32 sec4Ks.Length

            let ps = PseudoSeqCond< uint32 >( 0u, (>) sec4KsCnt )
            for index in ps do
                // At least two 4K sectors are required to output logs.
                if m_LogLength - m_NextLogWriteOffset < 8192u then
                    do! this.Flush()

                // Calculate the number of entries that can be output from the current log output position.
                let count = 
                    VhdxCorrupter.Max4KSectorCountFromLogCapacity ( m_LogLength - m_NextLogWriteOffset )
                    |> min ( sec4KsCnt - index )

                let updates = Array.init< struct( SEC4K_T * PooledBuffer ) >( int count ) ( fun i ->
                    let struct ( sectorNumber, dataSegment ) = sec4Ks.[ int index + i ]
                    let data = PooledBuffer.Rent( dataSegment.Array, dataSegment.Offset, dataSegment.Count )
                    struct ( sectorNumber, data )
                )

                // Output log entries
                do! this.WriteLogEntries structures updates requiredFileSizeAfterCommit
                ps.Next ( index + count )
        }

    /// <summary>
    ///  All the information recorded in the log will be reflected in the actual recording location, and the log will be deleted.
    /// </summary>
    member _.Flush () : Task<unit> =
        task {
            HLogger.Trace( LogID.V_TRACE, fun g -> g.Gen1( m_LogInfo, "VhdxLogManager.Flush" ) )

            if m_PendingEntries.Count > 0 then
                // Commit the actual BAT / Sector Bitmap sectors.
                for pendingEntry in m_PendingEntries do
                    // update file size if needed.
                    if m_FA.FileSize <> pendingEntry.RequiredFileSize then
                        do! m_FA.SetFileSize pendingEntry.RequiredFileSize

                    for struct ( sectorNumber, data ) in pendingEntry.Updates do
                        let fileOffset = uint64 sectorNumber * 4096UL
                        do! m_FA.Write fileOffset data.ArraySegment

                // Set log GUID to zero to represent that log is cleared.
                let! wverhd = VhdxCommons.UpdateHeader m_FA m_ImmHeader { m_VarHeader with LogGuid = Guid.Empty }
                m_VarHeader <- wverhd

                // Clear log cache data.
                m_NextLogSequenceNumber <- m_NextLogSequenceNumber + 1UL
                m_NextLogWriteOffset <- 0u
                for itr in m_PendingEntries do
                    for struct( _, d ) in itr.Updates do
                        d.Return()
                m_PendingEntries.Clear()
        }

    //=========================================================================
    // Private method

    /// <summary>
    ///  Output log entries.
    ///  Append one already-created logical group of metadata sectors.
    /// </summary>
    /// <param name="structures">
    ///  The VHDX structures data.
    /// </param>
    /// <param name="updates">
    ///  Updated data.
    /// </param>
    /// <param name="fileSizeAfterCommit">
    ///  File size after update.
    /// </param>
    /// <remarks>
    ///  If the active log does not have enough remaining capacity, it is
    ///  flushed before the supplied update is appended.
    /// </remarks>
    member private _.WriteLogEntries ( structures : VhdxStructures ) ( updates : struct( SEC4K_T * PooledBuffer )[] ) ( fileSizeAfterCommit : uint64 ) : Task =
        task {
            // A new transaction is required.
            if m_VarHeader.LogGuid = Guid.Empty then
                m_VarHeader <- { m_VarHeader with LogGuid = Guid.NewGuid() }
                m_NextLogSequenceNumber <- m_NextLogSequenceNumber + 1UL
                m_NextLogWriteOffset <- 0u
                for itr in m_PendingEntries do
                    for struct( _, d ) in itr.Updates do
                        d.Return()
                m_PendingEntries.Clear()

            let fileSizeBeforeCommit = m_FA.FileSize
            // Notice that tail value is always zero.
            let logEntry =
                VhdxCorrupter.CreateLogEntry updates 0u m_NextLogSequenceNumber m_VarHeader.LogGuid fileSizeBeforeCommit fileSizeAfterCommit
            do! VhdxCorrupter.WriteLogEntry m_FA structures.ImmHeader m_NextLogWriteOffset List.empty logEntry
            logEntry.Return()

            let pendingEntry = {
                Updates = updates
                RequiredFileSize = fileSizeAfterCommit
            }
            m_PendingEntries.Add pendingEntry

            m_NextLogWriteOffset <- m_NextLogWriteOffset + VhdxCorrupter.LogEntrySizeFrom4KSecCount ( uint32 updates.Length )
            m_NextLogSequenceNumber <- m_NextLogSequenceNumber + 1UL

            // Only the first entry of a transaction activates LogGuid.
            if m_PendingEntries.Count = 1 then
                let! wverhd = VhdxCommons.UpdateHeader m_FA m_ImmHeader m_VarHeader
                m_VarHeader <- wverhd
        }

