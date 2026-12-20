//=============================================================================
// Haruka Software Storage.
// VhdxChecker.fs : Implement a function to write RAW-format data to a specified location within a VHDX file.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Media.VhdxUtil

//=============================================================================
// Import declaration

open System
open System.IO
open System.Threading.Tasks
open System.Collections.Generic

open Haruka.Constants
open Haruka.Commons

//=============================================================================
// Class implementation

/// <summary>
///  Write RAW data to VHDX file.
/// </summary>
type VhdxWriter() =

    /// <summary>
    ///  Identify unused areas.
    /// </summary>
    /// <param name="structures">
    ///  VHDX file structures data.
    /// </param>
    /// <param name="fileSize">
    ///  Current file size.
    /// </param>
    /// <param name="maxPBCount">
    ///  Specify the maximum number of payload blocks to allocate.
    /// </param>
    /// <returns>
    ///  The start position of the unused area.
    ///  The size of a single unused area is the payload block length.
    /// </returns>
    static member BuildFreeList ( structures : VhdxStructures ) ( fileSize : uint64 ) ( maxPBCount : uint64 ) : uint64 [] =

        if fileSize <= 0UL then
            raise <| VhdxMediaException( "File size too small." )

        let mb = 1048576UL
        let payloadBlockSize = uint64 structures.VDI.PayloadBlockSize
        if payloadBlockSize = 0UL then
            raise <| VhdxMediaException( "Unexpected the payload block size value." )
        let chunkCount = Functions.CeilDiv fileSize mb

        // The maximum size of a virtual disk image is 64 TB.
        // While it is expected that the physical file size will not significantly exceed this, there is no guarantee.
        if chunkCount > uint64 Int32.MaxValue * 8UL then
            raise <| VhdxMediaException( "The file is too large to build the free-space bitmap." )

        let bitmap = PooledBuffer.RentAndInit ( Functions.CeilDiv chunkCount 8UL |> int )
        try
            let markRange ( start : uint64 ) ( length : uint64 ) ( errorMessage : string ) : unit =
                let finish = start + length
                if finish < start then
                    raise <| VhdxMediaException( errorMessage )
                let s = start / mb
                let f = Functions.CeilDiv finish mb
                Functions.SetBitflagPooledBuffer bitmap s f true

            // Header
            markRange 0UL mb ""

            // Log
            markRange structures.ImmHeader.LogOffset ( uint64 structures.ImmHeader.LogLength ) "Unexpected the log offset or the log length value."

            // Regions (metadata, BAT, etc.)
            for region in structures.Region.Entries do
                markRange region.FileOffset ( uint64 region.Length ) "Unexpected the region offset or the region length value."

            // Sector bitmap
            for entry in structures.BAT.SectorBitmap do
                if entry.SBState = BatEntryStateSB.SectorBitmapPresent then
                    markRange entry.FileOffset mb "Unexpected the sector bitmap offset value."

            // Payload blocks
            for entry in structures.BAT.Payloads do
                match entry.State with
                | PayloadFullyPresent
                | PayloadPartiallyPresent ->
                    markRange entry.FileOffset payloadBlockSize "Unexpected the payload block offset value."
                | _ -> ()

            let rec findUsedChunk ( chunk : uint64 ) ( endChunk : uint64 ) : uint64 voption =
                if chunk < endChunk then
                    let byteIndex = int ( chunk / 8UL )
                    let bitMask = 1uy <<< int ( chunk % 8UL )
                    if ( bitmap.[byteIndex] &&& bitMask ) <> 0uy then
                        ValueSome chunk
                    else
                        findUsedChunk ( chunk + 1UL ) endChunk
                else
                    ValueNone

            let rec findNextFree ( candidate : uint64 ) : struct( uint64 * uint64 ) voption =
                if candidate > fileSize || payloadBlockSize > fileSize - candidate then
                    ValueNone
                else
                    let endOffset = candidate + payloadBlockSize
                    let firstChunk = candidate / mb
                    let endChunk = Functions.CeilDiv endOffset mb
                    match findUsedChunk firstChunk endChunk with
                    | ValueNone ->
                        ValueSome struct ( candidate, endOffset )
                    | ValueSome usedChunk ->
                        let nextChunk = usedChunk + 1UL
                        let nextCandidate =
                            if nextChunk > UInt64.MaxValue / mb then
                                fileSize
                            else
                                min fileSize ( nextChunk * mb )
                        if nextCandidate <= candidate then
                            ValueNone
                        else
                            findNextFree nextCandidate

            Array.unfold ( fun ( candidate, allocated ) ->
                if allocated >= maxPBCount then
                    None
                else
                    match findNextFree candidate with
                    | ValueSome struct ( freeBlock, nextCandidate ) ->
                        Some ( freeBlock, ( nextCandidate, allocated + 1UL ) )
                    | ValueNone ->
                        None
            ) ( 0UL, 0UL )
        finally
            bitmap.Return()

    /// <summary>
    ///  If any payload blocks that will be needed in the future are not yet allocated,
    ///  those payload blocks will be newly allocated.
    ///  This function only updates the BAT entry in memory.
    /// </summary>
    /// <param name="structures">
    ///  VHDX structures data. The value of BAT is updated.
    /// </param>
    /// <param name="currentFileSize">
    ///  Current file size.
    /// </param>
    /// <param name="lba">
    ///  The starting position of the area where data will be written.
    ///  Offset in a virtual disk, per logical sector.
    /// </param>
    /// <param name="cnt">
    ///  The number of logical sectors in the area to be written to.
    /// </param>
    /// <returns>
    ///  Pair of BAT updated 4K sector numbers and the file size required after allocation.
    /// </returns>
    static member AllocatePayloadBlock ( structures : VhdxStructures ) ( currentFileSize : uint64 ) ( lba : BLKCNT64_T ) ( cnt : BLKCNT64_T ) : struct ( HashSet<SEC4K_T> * uint64 ) =

        let mediaBlkCnt = Functions.CalcBlockCount64 structures.VDI.VirtualDiskSize structures.VDI.LogicalSectorSize
        if not <| Functions.CheckAccessRangeBlock lba cnt mediaBlkCnt then
            raise <| VhdxMediaException( "Unexpected access range." )

        if cnt > blkcnt_me.zero64 then
            let pbSize = uint64 structures.VDI.PayloadBlockSize
            if pbSize = 0UL then
                raise <| VhdxMediaException( "Unexpected the payload block size value." )

            let updated4KSecs = HashSet<SEC4K_T>()
            let maxRequirePBCnt =
                let w = Functions.CalcBlockCount64 pbSize structures.VDI.LogicalSectorSize
                ( Functions.CeilDiv ( uint64 cnt ) ( uint64 w ) ) + 1UL

            // build free list
            use enumFreeList =
                VhdxWriter.BuildFreeList structures currentFileSize maxRequirePBCnt
                |> Array.toSeq
                |> _.GetEnumerator()

            // allocate space and update BAT entry
            let rec loop ( wcnt : BLKCNT64_T ) ( gfs : uint64 ) : uint64 =
                if wcnt < cnt then
                    let nextgfs =
                        VhdxWriter.UpdatePBForAllocate structures ( lba + wcnt ) enumFreeList gfs updated4KSecs
                    loop ( blkcnt_me.Incr wcnt ) nextgfs
                else
                    gfs
            let requiredFileSize = loop blkcnt_me.zero64 currentFileSize

            struct ( updated4KSecs, requiredFileSize )
        else
            struct ( HashSet<SEC4K_T>(), currentFileSize )

    /// <summary>
    ///  Allocate payload blocks to enable data writing to the specified LBA.
    /// </summary>
    /// <param name="structures">
    ///  VHDX structures data. The value of BAT is updated.
    /// </param>
    /// <param name="lba">
    ///  LBA of the location where data is to be written.
    /// </param>
    /// <param name="restFreeList">
    ///  A list of free areas available for allocation.
    /// </param>
    /// <param name="gfs">
    ///  The minimum file size required at this point in time.
    /// </param>
    /// <param name="updated4KSecs">
    ///  List of updated 4K sectors.
    /// </param>
    /// <returns>
    ///  Returns a pair consisting of a list of free areas and the requested file size.
    /// </returns>
    static member UpdatePBForAllocate
        ( structures : VhdxStructures )
        ( lba : BLKCNT64_T )
        ( restFreeList : IEnumerator<uint64> )
        ( gfs : uint64 )
        ( updated4KSecs : HashSet<SEC4K_T> )
        : uint64 =

        let mediaBlkCnt = Functions.CalcBlockCount64 structures.VDI.VirtualDiskSize structures.VDI.LogicalSectorSize
        if not <| Functions.CheckAccessRangeBlock lba blkcnt_me.one64 mediaBlkCnt then
            raise <| VhdxMediaException( "Unexpected access range." )

        let pbSize = uint64 structures.VDI.PayloadBlockSize
        let allocPBStat = if structures.VDI.HasParent then PayloadPartiallyPresent else PayloadFullyPresent;
        let struct( pbidx, _ ) = VhdxCommons.LBAtoPayloadBlockIndex lba structures
        let pb = structures.BAT.Payloads.[ int32 pbidx ]

        match pb.State with
        | PayloadNotPresent
        | PayloadUndefined
        | PayloadZero
        | PayloadUnapped ->

            // allocate free space
            let struct( fileoffset, nextgfs ) =
                if restFreeList.MoveNext() then
                    restFreeList.Current, gfs
                else
                    struct( gfs, ( gfs + pbSize ) )

            // update payload block BAT entry
            structures.BAT.Payloads.[ int32 pbidx ] <-
                {
                    pb with
                        State = allocPBStat;
                        FileOffset = fileoffset;
                }

            // calculate update 4K sector index
            let fpos = structures.BAT.BATRegionOffset + ( 8UL * pb.BatEntryIndex )
            let secidx = fpos / 4096UL |> sec4k_me.ofUInt64
            updated4KSecs.Add secidx |> ignore

            // To next LBA block
            nextgfs

        | PayloadFullyPresent
        | PayloadPartiallyPresent ->
            // Already allocated
            gfs

    /// <summary>
    ///  Mark the sector bitmap corresponding to the area to be updated as used.
    /// </summary>
    /// <param name="structures">
    ///  VHDX structures data. The value of BAT is updated.
    /// </param>
    /// <param name="lba">
    ///  The starting position of the area where data will be written.
    ///  Offset in a virtual disk, per logical sector.
    /// </param>
    /// <param name="cnt">
    ///  The number of logical sectors in the area to be written to.
    /// </param>
    /// <returns>
    ///  BAT updated 4K sector numbers
    /// </returns>
    /// <remarks>
    ///  The VHDX file must have a parent file.
    /// </remarks>
    static member UpdateSectorBitmap
        ( structures : VhdxStructures )
        ( updatedPB4K : HashSet<SEC4K_T> )
        ( lba : BLKCNT64_T )
        ( cnt : BLKCNT64_T )
        : Dictionary< SEC4K_T, ArraySegment<byte> > =

        let mediaBlkCnt = Functions.CalcBlockCount64 structures.VDI.VirtualDiskSize structures.VDI.LogicalSectorSize
        if not <| Functions.CheckAccessRangeBlock lba cnt mediaBlkCnt then
            raise <| VhdxMediaException( "Unexpected access range." )

        if cnt > blkcnt_me.zero64 then
            let updatedSB4K = Dictionary< SEC4K_T, ArraySegment<byte> >()
            for i in 0UL .. blkcnt_me.toUInt64 cnt - 1UL do
                let wcnt = blkcnt_me.ofUInt64 i
                VhdxWriter.UpdateSBForAllocate structures ( lba + wcnt ) updatedPB4K updatedSB4K |> ignore
            updatedSB4K
        else
            Dictionary< SEC4K_T, ArraySegment<byte> >()

    /// <summary>
    ///  Mark the sector corresponding to the specified LBA as used in the sector bitmap.
    /// </summary>
    /// <param name="structures">
    ///  VHDX structures data. The value of BAT is updated.
    /// </param>
    /// <param name="lba">
    ///  LBA newly put into use.
    /// </param>
    /// <param name="updatedPB4K">
    ///  Payload Block Update Information.
    /// </param>
    /// <param name="updatedSB4K">
    ///  Sector bitmap update information.
    /// </param>
    /// <returns>
    ///  Returns false if the specified LBA was already marked as used.
    /// </returns>
    static member UpdateSBForAllocate ( structures : VhdxStructures ) ( lba : BLKCNT64_T ) ( updatedPB4K : HashSet<SEC4K_T> ) ( updatedSB4K : Dictionary< SEC4K_T, ArraySegment<byte> > ) : bool =

        let mediaBlkCnt = Functions.CalcBlockCount64 structures.VDI.VirtualDiskSize structures.VDI.LogicalSectorSize
        if not <| Functions.CheckAccessRangeBlock lba blkcnt_me.one64 mediaBlkCnt then
            raise <| VhdxMediaException( "Unexpected access range." )

        if not structures.VDI.HasParent then
            raise <| VhdxMediaException( "The sector bitmap cannot be updated unless it is a differencing VHDX file." )

        let bat = structures.BAT
        let struct( sbIdx, bytePos, bitPos ) = VhdxCommons.LBAtoSectorBitmapIndex lba structures
        if sbIdx >= uint32 bat.SectorBitmap.Length then
            raise <| VhdxMediaException( "An unexpected lack of sector bitmaps has occurred." )

        let sbEntry = bat.SectorBitmap.[ int32 sbIdx ]
        if sbEntry.SBState <> BatEntryStateSB.SectorBitmapPresent || sbEntry.Bitmap.Length <> 0x100000 then
            raise <| VhdxMediaException( "Invalid sector bitmap allocation." )

        let sb = sbEntry.Bitmap
        let sbFileOffset = sbEntry.FileOffset
        let bitValue = ( sb.[ int32 bytePos ] >>> ( int32 bitPos ) ) &&& 1uy

        if bitValue <> 0uy then
            // If it is already marked as in use, there is nothing to do.
            false
        else
            // Set the bit flag to indicate that it is in use.
            sb.[ int32 bytePos ] <- sb.[ int32 bytePos ] ||| ( 1uy <<< ( int32 bitPos ) )

            // Record information on updated 4K sectors.
            let sec4k = ( sbFileOffset + ( uint64 bytePos ) ) / 4096UL
            let asoffset = sec4k * 4096UL - sbFileOffset |> int
            updatedSB4K.TryAdd( sec4k_me.ofUInt64 sec4k, ArraySegment( sb, asoffset, 4096 ) ) |> ignore

            if sb.[ int32 bytePos ] <> 0xFFuy then
                () // Unless the current byte is 0xFF, the payload BAT entry will not become PayloadFullyPresent.
            else
                // Determine whether all sector bitmaps belonging to the payload block BAT entry associated with the LBA in question have been set to 1.

                // Bitmap byte length corresponding to one PB
                let sbBytesCntPerPB = 1048576UL / bat.ChunkRatio |> int32

                // The starting position of the bitmap corresponding to the PB BAT entry to which the LBA in question belongs.
                let startSBPosAtCurPB = ( int32 bytePos / sbBytesCntPerPB ) * sbBytesCntPerPB
                
                let span = ReadOnlySpan<byte>( sb, startSBPosAtCurPB, sbBytesCntPerPB )
                if span.IndexOfAnyExcept( 0xFFuy ) <> -1 then
                    () // There are still unused logical sectors.
                else
                    let struct( pbidx, _ ) = VhdxCommons.LBAtoPayloadBlockIndex lba structures
                    bat.Payloads.[ int32 pbidx ] <-
                        {
                            bat.Payloads.[ int32 pbidx ] with
                                State = PayloadFullyPresent;
                        }

                    // calculate update 4K sector index
                    let fpos = bat.BATRegionOffset + ( 8UL * bat.Payloads.[ int32 pbidx ].BatEntryIndex )
                    let secidx = fpos / 4096UL |> sec4k_me.ofUInt64
                    updatedPB4K.Add secidx |> ignore
            true

    /// <summary>
    ///  Set an appropriate value for sector bitmaps that are not referenced.
    /// </summary>
    /// <param name="structures">
    ///  VHDX structures data. The value of BAT is updated.
    /// </param>
    /// <param name="updatedSB4K">
    ///  Sector bitmap update information.
    /// </param>
    /// <remarks>
    ///  When a payload block is allocated and becomes Partially Present, 
    ///  the sector bitmap values ​​are initialized beforehand so that they can be referenced.
    /// </remarks>
    static member ClearUnreferencedSB ( structures : VhdxStructures ) ( updatedSB4K : Dictionary< SEC4K_T, ArraySegment<byte> > ) : unit =

        if not structures.VDI.HasParent then
            raise <| VhdxMediaException( "The sector bitmap cannot be updated unless it is a differencing VHDX file." )
        let pbBlkCnt = Functions.CalcBlockCount64 ( uint64 structures.VDI.PayloadBlockSize ) structures.VDI.LogicalSectorSize
        let sbByteCntInPB = ( uint64 pbBlkCnt ) / 8UL |> int32
        
        let bat = structures.BAT
        for i = 0 to bat.Payloads.Length - 1 do
            let sbval1 =
                match  bat.Payloads.[i].State with
                | PayloadNotPresent
                | PayloadUndefined
                | PayloadUnapped ->
                    ValueSome 0x00uy
                | PayloadZero
                | PayloadFullyPresent ->
                    ValueSome 0xFFuy
                | PayloadPartiallyPresent ->
                    // If the payload block is partially present, 
                    // the sector bitmap should not be updated.
                    ValueNone

            match sbval1 with
            | ValueNone ->
                ()  // Skip current payload block.
            | ValueSome( sbval2 ) ->
                // Since the payload block length is at least 1MB,
                // there will be no fractional values.
                let lba = ( uint64 i ) * pbBlkCnt
                let struct( sbIdx, bytePos, _ ) = VhdxCommons.LBAtoSectorBitmapIndex lba structures

                // Note that the sector bitmap area corresponding to a single payload block is
                // always contained within a single sector bitmap.
                for j = 0 to sbByteCntInPB - 1 do
                    let bp = ( int32 bytePos ) + j

                    if sbIdx >= uint32 bat.SectorBitmap.Length then
                        raise <| VhdxMediaException( "An unexpected lack of sector bitmaps has occurred." )
                    let sbEntry = bat.SectorBitmap.[ int32 sbIdx ]
                    if sbEntry.SBState <> BatEntryStateSB.SectorBitmapPresent || sbEntry.Bitmap.Length <> 0x100000 then
                        raise <| VhdxMediaException( "Invalid sector bitmap allocation." )
                    if bp >= sbEntry.Bitmap.Length then
                        raise <| VhdxMediaException( "Unexpected sector bitmap length." )

                    if sbEntry.Bitmap.[bp] <> sbval2 then
                        sbEntry.Bitmap.[bp] <- sbval2

                        // Record information on updated 4K sectors.
                        let sbFileOffset = sbEntry.FileOffset
                        let sec4k = ( sbFileOffset + ( uint64 bp ) ) / 4096UL
                        let asoffset = sec4k * 4096UL - sbFileOffset |> int
                        updatedSB4K.TryAdd( sec4k_me.ofUInt64 sec4k, ArraySegment( sbEntry.Bitmap, asoffset, 4096 ) ) |> ignore

    /// <summary>
    ///  Write PayloadBATEntry data to the buffer
    /// </summary>
    /// <param name="buf">
    ///  Buffer where data will be written.
    /// </param>
    /// <param name="offset">
    ///  The offset in the buffer where the data will be written.
    /// </param>
    /// <param name="">
    ///  The payload BAT entry that should be written to the buffer.
    /// </param>
    static member PayloadBlockEntryToBytes ( buf : byte[] ) ( offset : uint32 ) ( e : PayloadBATEntry ) : unit =
        let a =
            match e.State with
            | PayloadNotPresent ->
                0UL
            | PayloadUndefined ->
                1UL
            | PayloadZero ->
                2UL
            | PayloadUnapped ->
                3UL
            | PayloadFullyPresent ->
                6UL
            | PayloadPartiallyPresent ->
                7UL
        let d = ( e.FileOffset &&& 0xFFFFFFFFFFF00000UL ) ||| a
        ByteFunc.WriteU64LE buf offset d

    /// <summary>
    ///  Write SectorBitmapBATEntry data to the buffer
    /// </summary>
    /// <param name="buf">
    ///  Buffer where data will be written.
    /// </param>
    /// <param name="offset">
    ///  The offset in the buffer where the data will be written.
    /// </param>
    /// <param name="">
    ///  The sector bitmap BAT entry that should be written to the buffer.
    /// </param>
    static member SectorBitmapEntryToBytes ( buf : byte[] ) ( offset : uint32 ) ( e : SectorBitmapBATEntry ) : unit =
        let a =
            match e.SBState with
            | BatEntryStateSB.SectorBitmapNotPresent ->
                0UL
            | BatEntryStateSB.SectorBitmapPresent ->
                6UL
        let d = ( e.FileOffset &&& 0xFFFFFFFFFFF00000UL ) ||| a
        ByteFunc.WriteU64LE buf offset d

    /// <summary>
    ///  Create BAT table from 4K sector number.
    /// </summary>
    /// <param name="bat">
    ///  BAT entry data.
    /// </param>
    /// <param name="secnum">
    ///  4K sector number that was updated.
    /// </param>
    /// <param name="secnum">
    ///  4K sector number that was updated.
    /// </param>
    /// <param name="buffer">
    ///  The buffer into which BAT entry data is to be written. It must be at least 4096 bytes in size.
    /// </param>
    static member CreateBATEntryTableFrom4KSectorNumber ( bat : BatEntries ) ( secnum : SEC4K_T ) ( buffer : byte[] ) : unit =

        let bat4k = bat.BATRegionOffset / 4096UL
        let bat4kcnt = bat.BATRegionLength / 4096u |> uint64
        let secnum_u64 = uint64 secnum
        if secnum_u64 < bat4k || bat4k + bat4kcnt <= secnum_u64 then
            raise <| VhdxMediaException( "Out of range 4K sector number." )
        if buffer.Length < 4096 then
            raise <| VhdxMediaException( "The buffer length is insufficient. It must be at least 4096 bytes." )
        let chunkRatio = bat.ChunkRatio

        // Number of BAT entries written to one 4K sector
        let count = 4096UL / 8UL

        // Index of the BAT entry that will be the starting position of the output
        let sBATIdx = ( uint64 secnum - bat4k ) * count

        // Number of BAT entries to be output
        let count2 = ( min ( sBATIdx + count ) bat.BatEntryCount )
        if count2 > sBATIdx then
            let count3 = count2 - sBATIdx
            for i in 0UL .. count3 - 1UL do
                let idx = sBATIdx + i
                if ( idx + 1UL ) % ( chunkRatio + 1UL ) = 0UL then
                    let sbidx = idx / ( chunkRatio + 1UL )
                    VhdxWriter.SectorBitmapEntryToBytes buffer ( uint32 i * 8u ) bat.SectorBitmap.[ int32 sbidx ]
                else
                    let pbidx =
                        let w = idx / ( chunkRatio + 1UL )
                        let w2 = w * chunkRatio
                        let w3 = idx % ( chunkRatio + 1UL )
                        w2 + w3
                        |> int32
                    if pbidx < bat.Payloads.Length then
                        VhdxWriter.PayloadBlockEntryToBytes buffer ( uint32 i * 8u ) bat.Payloads.[ pbidx ]

    /// <summary>
    ///  Output the updated BATEntry
    /// </summary>
    /// <param name="fs">
    ///  File stream for the VHDX file.
    /// </param>
    /// <param name="structures">
    ///  VHDX file structures data.
    /// </param>
    /// <param name="verhd">
    ///  Latest header values.
    /// </param>
    /// <param name="sec4Ks">
    ///  4K sector number representing the updated range within the BAT entry.
    /// </param>
    /// <param name="reqFileSize">
    ///  File size required after update.
    /// </param>
    /// <returns>
    ///  Next header sequence number.
    /// </returns>
    static member WriteUpdatedBAT ( fa : FileAccessor ) ( structures : VhdxStructures ) ( verhd : VhdxMutableHeader ) ( sec4Ks : SEC4K_T[] ) ( reqFileSize : uint64 ) : Task<VhdxMutableHeader> =
        task {
            let logLength = structures.ImmHeader.LogLength
            if logLength = 0u then
                raise <| VhdxMediaException( "Unexpected log area size." )

            let logEntryUnit = VhdxCorrupter.Max4KSectorCountFromLogCapacity logLength |> int
            let cycleCount = Functions.CeilDiv sec4Ks.Length logEntryUnit

            let ps = PseudoSeqStat< struct( int32 * VhdxMutableHeader ), VhdxMutableHeader >( struct( 0, verhd ) )
            for struct( cycle, wverhd ) in ps do
                if cycle < cycleCount then
                    let widx = cycle * logEntryUnit
                    let wcnt = min logEntryUnit ( sec4Ks.Length - widx )
                    let newLogGuid = Guid.NewGuid()
                    let currentFileSize = fa.GetFileSize()

                    // Write log entry
                    let listSec4K_BatData =
                        Array.init wcnt ( fun j ->
                            let sector4KNumber = sec4Ks.[ widx + j ]
                            let data = PooledBuffer.Rent 4096
                            VhdxWriter.CreateBATEntryTableFrom4KSectorNumber structures.BAT sector4KNumber data.Array
                            struct ( sector4KNumber, data )
                        )
                    let logEntries =
                        VhdxCorrupter.CreateLogEntry listSec4K_BatData 0u 1UL newLogGuid currentFileSize reqFileSize
                    do! VhdxCorrupter.WriteLogEntry fa structures.ImmHeader 0u List.empty logEntries
                    logEntries.Return()

                    // Update header( Update LogGuid )
                    let! wverhd1 = VhdxCommons.UpdateHeader fa structures.ImmHeader { wverhd with LogGuid = newLogGuid }

                    // Set file size
                    if currentFileSize <> reqFileSize then
                        do! fa.SetFileSize( reqFileSize )

                    // Write BAT data to file
                    for struct ( sec4k, batData ) in listSec4K_BatData do
                        do! fa.Write ( uint64 sec4k * 4096UL ) batData.ArraySegment
                        batData.Return()

                    // Update header ( Set LogGuid to zero )
                    let! wverhd2 = VhdxCommons.UpdateHeader fa structures.ImmHeader { wverhd1 with LogGuid = Guid() }

                    ps.Continue( struct( cycle + 1, wverhd2 ) )
                else
                    ps.Break wverhd
            return ps.LastValue |> _.Value
        }

    /// <summary>
    ///  Output the updated sector bitmap data.
    /// </summary>
    /// <param name="fa">
    ///  File accessor for the VHDX file.
    /// </param>
    /// <param name="structures">
    ///  The VHDX file structures data.
    /// </param>
    /// <param name="verhd">
    ///  Latest header values.
    /// </param>
    /// <param name="sec4Ks">
    ///  The updated sector bitmap and the 4K sector number to which the output will be located.
    /// </param>
    /// <returns>
    ///  Next header sequence number.
    /// </returns>
    static member WriteUpdatedSB ( fa : FileAccessor ) ( structures : VhdxStructures ) ( verhd : VhdxMutableHeader ) ( sec4Ks : struct( SEC4K_T * ArraySegment<byte> ) [] ) : Task<VhdxMutableHeader> =
        task {
            let logLength = structures.ImmHeader.LogLength
            if logLength = 0u then
                raise <| VhdxMediaException( "Unexpected log area size." )

            let logEntryUnit =
                VhdxCorrupter.Max4KSectorCountFromLogCapacity logLength
                |> int
            let cycleCount = Functions.CeilDiv sec4Ks.Length logEntryUnit

            let ps = PseudoSeqStat< struct ( int32 * VhdxMutableHeader ), VhdxMutableHeader >( struct( 0, verhd ) )
            for struct ( cycle, wverhd ) in ps do
                if cycle < cycleCount then
                    let widx = cycle * logEntryUnit
                    let wcnt = min logEntryUnit ( sec4Ks.Length - widx )
                    let newLogGuid = Guid.NewGuid()
                    let currentFileSize = fa.FileSize

                    // Write log entry
                    let listSec4K_SBData =
                        sec4Ks.[ widx .. widx + wcnt - 1 ]
                        |> Array.map ( fun struct( s, d ) -> struct( s, PooledBuffer.Rent( d.Array, d.Offset, d.Count ) ) )
                    let logEntries = VhdxCorrupter.CreateLogEntry listSec4K_SBData 0u 1UL newLogGuid currentFileSize currentFileSize
                    do! VhdxCorrupter.WriteLogEntry fa structures.ImmHeader 0u List.empty logEntries
                    logEntries.Return()

                    // Update header( Update LogGuid )
                    let! wverhd1 = VhdxCommons.UpdateHeader fa structures.ImmHeader { wverhd with LogGuid = newLogGuid }

                    // Write updated structures data to file
                    for struct ( sec4k, sbData ) in listSec4K_SBData do
                        do! fa.Write ( uint64 sec4k * 4096UL ) sbData.ArraySegment

                    // Update header ( Set LogGuid to zero )
                    let! wverhd2 = VhdxCommons.UpdateHeader fa structures.ImmHeader { wverhd1 with LogGuid = Guid() }
                    ps.Continue( struct( cycle + 1, wverhd2 ) )
                else
                    ps.Break wverhd
            return ps.LastValue |> _.Value
        }
   
    /// <summary>
    ///  Write the RAW data to the allocated payload block.
    /// </summary>
    /// <param name="rawfs">
    ///  File stream for the RAW data file.
    /// </param>
    /// <param name="vhdxfs">
    ///  File accessor for the HDX file.
    /// </param>
    /// <param name="lba">
    ///  Location where RAW data is written.
    /// </param>
    /// <param name="structures">
    ///  The VHDX file structures data.
    /// </param>
    static member OutputRawData ( rawfs : Stream ) ( vhdxfs : FileAccessor ) ( lba : BLKCNT64_T ) ( structures : VhdxStructures ) : Task =
        task {
            let sectorSize = structures.VDI.LogicalSectorSize |> Blocksize.toUInt64
            let rawDataSec = Functions.CalcBlockCount64 ( uint64 rawfs.Length ) structures.VDI.LogicalSectorSize
            let vdss = Functions.CalcBlockCount64 structures.VDI.VirtualDiskSize structures.VDI.LogicalSectorSize
            if not( Functions.CheckAccessRangeBlock  lba rawDataSec vdss ) then
                raise <| VhdxMediaException( "Out of access range." )

            if blkcnt_me.zero64 < rawDataSec then
                let buffer = Array.zeroCreate< byte >( int32 sectorSize )
                rawfs.Seek( 0L, SeekOrigin.Begin ) |> ignore

                for i in 0UL .. ( uint64 rawDataSec ) - 1UL do
                    let curlba = blkcnt_me.ofUInt64 i + lba

                    let struct( badIndex, offsetInBat ) = VhdxCommons.LBAtoPayloadBlockIndex curlba structures
                    let pb = structures.BAT.Payloads.[ int32 badIndex ]
                    if not ( pb.State.IsPayloadFullyPresent || pb.State.IsPayloadPartiallyPresent ) then
                        raise <| VhdxMediaException( "Payload is not allocated." )

                    let pbStartPos = pb.FileOffset
                    let offsetInPB = ( uint64 offsetInBat ) * sectorSize
                    rawfs.ReadExactly( buffer, 0, int32 sectorSize )
                    do! vhdxfs.WriteArray ( pbStartPos + offsetInPB ) buffer
        }

    /// <summary>
    ///  Write RAW data to VHDX file.
    /// </summary>
    /// <param name="vhdxFile">
    ///  VHDX file what to be updated.
    /// </param>
    /// <param name="rawFileName">
    ///  RAW data file what to be wrote.
    /// </param>
    /// <param name="lba">
    ///  Address in virtual disk whete raw data to be wrote.
    /// </param>
    static member Write ( vhdxFile : FileAccessor ) ( rawFileName : string ) ( lba : BLKCNT64_T ) : Task =
        task {
            let! structures = VhdxReader.ReadVhdx vhdxFile
            let sectorSize = structures.VDI.LogicalSectorSize |> Blocksize.toUInt64
            let vdss = Functions.CalcBlockCount64 structures.VDI.VirtualDiskSize structures.VDI.LogicalSectorSize
            use rawfs = new FileStream( rawFileName, FileMode.Open, FileAccess.Read, FileShare.None )
            let rawDataLength = rawfs.Length |> uint64
            let rawDataSec = Functions.CalcBlockCount64 rawDataLength structures.VDI.LogicalSectorSize

            if rawDataSec = blkcnt_me.zero64 then
                raise <| VhdxMediaException( rawFileName, "Specified RAW data is empty." )
            if ( blkcnt_me.toUInt64 rawDataSec * uint64 sectorSize ) <> rawDataLength then
                raise <| VhdxMediaException( rawFileName, "RAW data length must be multiple of sector size." )
            if not ( Functions.CheckAccessRangeBlock lba rawDataSec vdss ) then
                let msg = sprintf "The target write range is outside the bounds of the virtual disk image."
                raise <| VhdxMediaException( vhdxFile.FileName, msg )

            // Flash log entries
            let! verhd1 =
                if structures.Log.Length > 0 then
                    VhdxChecker.FlushLog vhdxFile structures
                else
                    Task.FromResult structures.LoadedVarHeader

            // Update FileWriteGuid and DataWriteGuid
            let! verhd2 = VhdxCommons.UpdateFileWriteGuidAndDataWriteGuid vhdxFile structures verhd1

            // Allocate Payload block. structures will be updated.
            let struct( updatedPB4K, requiredFileSize ) =
                VhdxWriter.AllocatePayloadBlock structures vhdxFile.FileSize lba rawDataSec

            // Update sector bitmap.
            let updated4KSecsForSB =
                if structures.VDI.HasParent then
                    VhdxWriter.UpdateSectorBitmap structures updatedPB4K lba rawDataSec
                    |> Seq.map ( fun itr -> struct( itr.Key, itr.Value ) )
                    |> Seq.toArray
                else
                    Array.empty
            let updated4KSecsForBAT = Seq.toArray updatedPB4K

            // Output the updated BATEntry
            let! verhd3 = VhdxWriter.WriteUpdatedBAT vhdxFile structures verhd2 updated4KSecsForBAT requiredFileSize
 
            // Output sector bitmap.
            let! verhd4 =
                if updated4KSecsForSB.Length > 0 then
                    VhdxWriter.WriteUpdatedSB vhdxFile structures verhd3 updated4KSecsForSB
                else
                    Task.FromResult verhd3

            // Output RAW data
            do! VhdxWriter.OutputRawData rawfs vhdxFile lba structures
        }

