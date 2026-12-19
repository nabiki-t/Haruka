//=============================================================================
// Haruka Software Storage.
// VhdxReader.fs : Define a function to read the structural data of a VHDX file.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Media.VhdxUtil

//=============================================================================
// Import declaration

open System
open System.IO
open System.Text
open System.Threading.Tasks
open System.Collections.Generic
open System.Runtime.ExceptionServices

open Haruka.Constants
open Haruka.Commons

// ============================================================================
/// class implementation of VHDX file structures reader.

type VhdxReader() =

    /// <summary>
    ///  Read the VHDX file and retrieve the all of structures.
    /// </summary>
    /// <param name="filePath">
    ///  VHDX file name.
    /// </param>
    /// <returns>
    ///  Retrieved structures data.
    /// </returns>
    static member ReadVhdx ( fa : FileAccessor ) : Task<VhdxStructures> =
        task {
            let fileSize = fa.GetFileSize()
            if fileSize < 0x30000UL then
                let msg = sprintf "The VHDX file is too small. FileSize=%d" fileSize
                raise <| VhdxMediaException( fa.FileName, msg )

            // Validating the file type identifier and obtaining the creator
            let! creator = VhdxReader.ReadFileTypeIdentifier fa

            // Load the header
            let! immheader, varheader = VhdxReader.ReadHeaders fa

            // Retrieve log information (active log entries only)
            let! log = task {
                if immheader.LogLength > 0u && varheader.LogGuid <> Guid.Empty then
                    let logData = Array.zeroCreate<byte>( int immheader.LogLength )
                    do! fa.Read immheader.LogOffset ( ArraySegment logData )
                    let e = VhdxReader.ReadActiveLogSequense logData varheader.LogGuid
                    if e.Length = 0 then
                        raise <| VhdxMediaException( fa.FileName, "No valid logs exist." )

                    // Verify the value of FlushedFileOffset in the last entry.
                    let headFFO = ( e |> List.last ).FlushedFileOffset
                    if fileSize < headFFO then
                        let msg = sprintf "The file has been truncated. FlushedFileOffset=%d" headFFO
                        raise <| VhdxMediaException( fa.FileName, msg )
                    return e
                else
                    return []
            }

            let lastFileSize =
                if log.Length > 0 then
                    ( log |> List.last ).LastFileOffset
                else
                    fileSize |> uint64

            // Read Region table 1 0x30000
            let! regionTable1Buf = VhdxReader.ReadBytesWithLog log lastFileSize fa 0x30000UL 65536u
            let regionTable1 = VhdxReader.ReadRegionTable regionTable1Buf lastFileSize

            // Read Region table 2 0x40000
            let! regionTable2Buf = VhdxReader.ReadBytesWithLog log lastFileSize fa 0x40000UL 65536u
            let regionTable2 = VhdxReader.ReadRegionTable regionTable2Buf lastFileSize

            // Region Table List
            let regionTables =
                [
                    if regionTable1.IsSome then
                        let r =
                            regionTable1.Value.Entries
                            |> List.exists ( fun itr ->
                                Functions.CheckOverlap_uint64 immheader.LogOffset ( uint64 immheader.LogLength ) itr.FileOffset ( uint64 itr.Length )
                            )
                        if not r then yield regionTable1.Value;
                    if regionTable2.IsSome then
                        let r =
                            regionTable2.Value.Entries
                            |> List.exists ( fun itr ->
                                Functions.CheckOverlap_uint64 immheader.LogOffset ( uint64 immheader.LogLength ) itr.FileOffset ( uint64 itr.Length )
                            )
                        if not r then yield regionTable2.Value;
                ]
            let currentRegionTable =
                if regionTables.Length = 0 then
                    raise <| VhdxMediaException( fa.FileName, "No valid region table exists." )
                regionTables.[0]

            // Get the locations of the metadata region and BAT region.
            let metadataRegion =
                currentRegionTable.Entries
                |> List.tryFind ( fun e -> e.Guid = VhdxCommons.REGENT_TYPE_METADATA )
            if metadataRegion.IsNone then
                raise <| VhdxMediaException( fa.FileName, "Metadata region not found.")

            let batRegion =
                currentRegionTable.Entries
                |> List.tryFind ( fun e -> e.Guid = VhdxCommons.REGENT_TYPE_BAT )
            if batRegion.IsNone then
                raise <| VhdxMediaException( fa.FileName, "BAT region not found.")

            // Read metadata region.
            let! metadataBuf = VhdxReader.ReadBytesWithLog log lastFileSize fa metadataRegion.Value.FileOffset metadataRegion.Value.Length
            let virtualDiskInfo = VhdxReader.ReadMetadata metadataBuf

            // Read BAT
            let! batEntries = VhdxReader.ReadBat log lastFileSize fa batRegion.Value virtualDiskInfo

            batEntries.Payloads
            |> Array.iter ( fun pitr ->
                if pitr.State = BatEntryStatePB.PayloadFullyPresent || pitr.State = BatEntryStatePB.PayloadPartiallyPresent then
                    // Verify that the area indicated by the BAT entry does not overlap with the log area.
                    let r1 = Functions.CheckOverlap_uint64 immheader.LogOffset ( uint64 immheader.LogLength ) pitr.FileOffset ( uint64 virtualDiskInfo.PayloadBlockSize )
                    if r1 then
                        raise <| VhdxMediaException( fa.FileName, "The payload must not overlap with the log area." )

                    // Verify that the area indicated by the BAT entry does not overlap with the another area.
                    let r2 =
                        currentRegionTable.Entries
                        |> List.exists ( fun ritr ->
                            Functions.CheckOverlap_uint64 pitr.FileOffset ( uint64 virtualDiskInfo.PayloadBlockSize ) ritr.FileOffset ( uint64 ritr.Length )
                        )
                    if r2 then
                        raise <| VhdxMediaException( fa.FileName, "The payload must not overlap with other areas." )
            )
            batEntries.SectorBitmap
            |> Array.iter ( fun sitr ->
                if sitr.SBState = BatEntryStateSB.SectorBitmapPresent then
                    // Verify that the area indicated by the BAT entry does not overlap with the log area.
                    let r1 = Functions.CheckOverlap_uint64 immheader.LogOffset ( uint64 immheader.LogLength ) sitr.FileOffset 0x100000UL
                    if r1 then
                        raise <| VhdxMediaException( fa.FileName, "The sector bitmap must not overlap with the log area." )

                    // Verify that the area indicated by the BAT entry does not overlap with the another area.
                    let r2 =
                        currentRegionTable.Entries
                        |> List.exists ( fun ritr ->
                            Functions.CheckOverlap_uint64 sitr.FileOffset 0x100000UL ritr.FileOffset ( uint64 ritr.Length )
                        )
                    if r2 then
                        raise <| VhdxMediaException( fa.FileName, "The sector bitmap must not overlap with other areas." )
            )

            if virtualDiskInfo.HasParent then
                // For differential VHDX files, if a PartiallyPresent payload BAT entry exists,
                // a corresponding sector bitmap BAT entry must also exist.
                batEntries.Payloads
                |> Array.filter ( _.State.IsPayloadPartiallyPresent )
                |> Array.iteri ( fun idx itr ->
                    let j = idx / int32 batEntries.ChunkRatio  // Index of sector bitmap BAT entry
                    if batEntries.SectorBitmap.[j].Bitmap.Length = 0 then
                        let msg = "There is no sector bitmap BAT entry corresponding to the payload BAT entry for PartiallyPresent."
                        raise <| VhdxMediaException( fa.FileName, msg )
                )
            else
                // If there is no parent, the PartiallyPresent payload BAT entry must not exist.
                if batEntries.Payloads |> Array.exists ( _.State.IsPayloadPartiallyPresent ) then
                    let msg = "A fixed or dynamic VHDX file exists with a payload BAT entry for PartiallyPresent."
                    raise <| VhdxMediaException( fa.FileName, msg ) 

                // If a parent does not exist, a sector bitmap BAT entry must not exist.
                if batEntries.SectorBitmap |> Array.exists ( fun itr -> itr.Bitmap.Length > 0 ) then
                    let msg = "The VHDX file has either fixed or dynamic sector bitmap BAT entries assigned to it."
                    raise <| VhdxMediaException( fa.FileName, msg ) 

            return {
                Creator = creator;
                ImmHeader = immheader;
                LoadedVarHeader = varheader;
                Log = log;
                LastFileSize_AtLoaded = lastFileSize;
                Region = currentRegionTable;
                VDI = virtualDiskInfo;
                BAT = batEntries;
            }
        }

    /// <summary>
    /// Retrieve all of VHDX file structures, including the parent VHDX file.
    /// </summary>
    /// <param name="fa">
    ///  FileAccessor object for VHDX file.
    /// </param>
    /// <returns>
    ///  Retrieved structures data.
    /// </returns>
    static member ReadAllStructures( fa : FileAccessor ) : Task<( FileAccessor * VhdxStructures )[]> =
        task {
            let accSuccess = List<FileAccessor * VhdxStructures>()
            let accForException = List<FileAccessor>()
            try
                let ps = PseudoSeq< struct ( FileAccessor * Guid voption ) >( struct( fa, ValueNone ) )
                for struct( fn, expDWG ) in ps do
                    // Read metadata
                    let! meta = VhdxReader.ReadVhdx fn
                    let hasParent = meta.VDI.HasParent

                    // Check Data Write Guid
                    if expDWG.IsSome && meta.LoadedVarHeader.DataWriteGuid <> expDWG.Value then
                        raise <| VhdxMediaException( fa.FileName, "Data Write Guid does not match" )

                    // Check if a File Write GUID with the same one already exists.
                    for ( _, itr ) in accSuccess do
                        if itr.LoadedVarHeader.FileWriteGuid = meta.LoadedVarHeader.FileWriteGuid then
                            raise <| VhdxMediaException( fa.FileName, "The same file is specified as the parent VHDX file." )

                    if not hasParent then
                        // If there is no parent file, add the current file to the list and finish.
                        accSuccess.Add( fn, meta )
                        ps.Break()
                    else
                        // The value of parent_linkage is the DataWriteGuid value expected in the parent VHDX file.
                        let struct( parentDataWriteGuid, plt ) = VhdxCommons.GetParentFileName meta
                        let parentFileName =
                            match plt with
                            | RelativePath x ->
                                Path.Combine( [| Path.GetDirectoryName fn.FileName; x; |] )
                            | VolumePath x ->
                                x
                            | AbsoluteWin32Path x ->
                                x
                        let parentFA = FileAccessor( parentFileName, fn.Multiplicity, fn.ReadOnly )
                        accForException.Add parentFA

                        // Read next parent VHDX file.
                        accSuccess.Add( fn, meta )
                        ps.Continue( parentFA, ( ValueSome parentDataWriteGuid ) )

                accSuccess.Reverse()
                let rv = accSuccess.ToArray()

                // Verify that the metadata matches.
                for i = 1 to rv.Length - 1 do
                    let vdi0 = ( snd rv.[0] ).VDI
                    let vdix = ( snd rv.[i] ).VDI
                    if vdi0.VirtualDiskSize <> vdix.VirtualDiskSize then
                        let msg = sprintf "The virtual disk size of the parent (%d) does not match." i
                        raise <| VhdxMediaException( fa.FileName, msg )
                    if vdi0.VirtualDiskId <> vdix.VirtualDiskId then
                        let msg = sprintf "The virtual disk ID of the parent (%d) does not match." i
                        raise <| VhdxMediaException( fa.FileName, msg )
                    if vdi0.LogicalSectorSize <> vdix.LogicalSectorSize then
                        let msg = sprintf "The logical sector size of the parent (%d) does not match." i
                        raise <| VhdxMediaException( fa.FileName, msg )
                    if vdi0.PhysicalSectorSize <> vdix.PhysicalSectorSize then
                        let msg = sprintf "The physical sector size of the parent (%d) does not match." i
                        raise <| VhdxMediaException( fa.FileName, msg )
            
                return rv
            with
            | _ as x ->
                accSuccess.Clear()
                accForException.ForEach _.Close()
                accForException.Clear()
                ExceptionDispatchInfo.Capture( x ).Throw()
                return raise( Exception() )
        }

    /// <summary>
    ///  Read file type identifier
    /// </summary>
    /// <param name="fa">
    ///  File accessor for opened VHDX file.
    /// </param>
    /// <returns>
    ///  creator string.
    /// </returns>
    static member ReadFileTypeIdentifier ( fa : FileAccessor ) : Task<string> =
        task {
            // signature
            let sigBuf = Array.zeroCreate<byte> 8 
            do! fa.Read 0UL ( ArraySegment sigBuf )
            let signature = ByteFunc.ReadU64BE sigBuf 0u
            if signature <> 0x7668647866696C65UL then
                raise <| VhdxMediaException( fa.FileName, sprintf "File type identifier signature mismatch. Signature=0x%016X" signature )

            // Creator
            let wv = Array.zeroCreate<byte> ( 512 )
            do! fa.Read 8UL ( ArraySegment wv )
            let rs =
                wv
                |> Encoding.Unicode.GetString
                |> _.Replace( "\000", "" )
                |> _.Trim()
            return rs
        }

    /// <summary>
    ///  Read headers.
    /// </summary>
    /// <param name="fa">
    ///  File accessor for opened VHDX file.
    /// </param>
    /// <returns>
    ///  Retrieved VHDX file headeres.
    /// </returns>
    static member ReadHeaders ( fa : FileAccessor ) : Task< ( VhdxHeader * VhdxMutableHeader ) > =
        task {
            let fileSize = fa.GetFileSize()

            // Read header 0 (offset=0x10000)
            let header0Buf = Array.zeroCreate<byte> 4096
            do! fa.Read 0x10000UL ( ArraySegment header0Buf )
            let immheader0 = {
                Signature = ByteFunc.ReadU32BE header0Buf 0u;
                Checksum = ByteFunc.ReadU32LE header0Buf 4u;
                LogVersion = ByteFunc.ReadU16LE header0Buf 64u;
                Version = ByteFunc.ReadU16LE header0Buf 66u;
                LogLength = ByteFunc.ReadU32LE header0Buf 68u;
                LogOffset = ByteFunc.ReadU64LE header0Buf 72u;
                Offset = 0x10000UL;
                Index = 0;
            }
            let verheader0 = {
                SequenceNumber = ByteFunc.ReadU64LE header0Buf 8u;
                FileWriteGuid = ByteFunc.ReadGuid header0Buf 16u;
                DataWriteGuid = ByteFunc.ReadGuid header0Buf 32u;
                LogGuid = ByteFunc.ReadGuid header0Buf 48u;
            }

            let header0Enable =
                let c0 = VhdxCommons.CheckHeaderChecksum header0Buf immheader0.Checksum && immheader0.Signature = 0x68656164u
                let c1 = immheader0.LogVersion = 0us
                let c2 = immheader0.Version = 1us
                let c3 = immheader0.LogLength &&& 0x000FFFFFu = 0u             // Multiples of 1MB
                let c4 = immheader0.LogOffset &&& 0x00000000000FFFFFUL = 0UL   // Multiples of 1MB
                let c5 = ( int32 immheader0.LogLength ) >= 1048576
                let c6 = ( int64 immheader0.LogOffset ) >= 1048576L
                let c7 = immheader0.LogOffset + ( uint64 immheader0.LogLength ) <= fileSize
                let c8 = immheader0.LogOffset + ( uint64 immheader0.LogLength ) <= 0x0000400000000000UL   // 64TB or less
                c0 && c1 && c2 && c3 && c4 && c5 && c6 && c7 && c8

            // Read header 1 (offset=0x20000)
            let header1Buf = Array.zeroCreate<byte> 4096
            do! fa.Read 0x20000UL ( ArraySegment header1Buf )
            let immheader1 = {
                Signature = ByteFunc.ReadU32BE header1Buf 0u;
                Checksum = ByteFunc.ReadU32LE header1Buf 4u;
                LogVersion = ByteFunc.ReadU16LE header1Buf 64u;
                Version = ByteFunc.ReadU16LE header1Buf 66u;
                LogLength = ByteFunc.ReadU32LE header1Buf 68u;
                LogOffset = ByteFunc.ReadU64LE header1Buf 72u;
                Offset = 0x20000UL;
                Index = 1;
            }
            let verheader1 = {
                SequenceNumber = ByteFunc.ReadU64LE header1Buf 8u;
                FileWriteGuid = ByteFunc.ReadGuid header1Buf 16u;
                DataWriteGuid = ByteFunc.ReadGuid header1Buf 32u;
                LogGuid = ByteFunc.ReadGuid header1Buf 48u;
            }

            let header1Enable =
                let c0 = VhdxCommons.CheckHeaderChecksum header1Buf immheader1.Checksum && immheader1.Signature = 0x68656164u
                let c1 = immheader1.LogVersion = 0us
                let c2 = immheader1.Version = 1us
                let c3 = immheader1.LogLength &&& 0x000FFFFFu = 0u             // Multiples of 1MB
                let c4 = immheader1.LogOffset &&& 0x00000000000FFFFFUL = 0UL   // Multiples of 1MB
                let c5 = ( int32 immheader1.LogLength ) >= 1048576
                let c6 = ( int64 immheader1.LogOffset ) >= 1048576L
                let c7 = immheader1.LogOffset + ( uint64 immheader1.LogLength ) <= fileSize
                let c8 = immheader1.LogOffset + ( uint64 immheader1.LogLength ) <= 0x0000400000000000UL   // 64TB or less
                c0 && c1 && c2 && c3 && c4 && c5 && c6 && c7 && c8

            // Determine which headers to use
            if header0Enable && header1Enable then
                if verheader0.SequenceNumber >= verheader1.SequenceNumber then
                    return ( immheader0, verheader0 )
                else
                    return ( immheader1, verheader1 )
            elif header0Enable && not header1Enable then
                return ( immheader0, verheader0 )
            elif not header0Enable && header1Enable then
                return ( immheader1, verheader1 )
            else
                return raise <| VhdxMediaException( fa.FileName, "No valid header exists." )
        }

    /// <summary>
    ///  Read log data sector.
    /// </summary>
    /// <param name="data">
    ///  Log data of the loaded VHDX file.
    /// </param>
    /// <param name="offset">
    ///  Offset in data.
    /// </param>
    /// <param name="seqNum">
    ///  Sequence number of the log entry.
    /// </param>
    /// <returns>
    ///  Values ​​of log data sectors, excluding signature and sequence numbers.
    ///  If there is an error in the data, an array of length 0 is returned.
    /// </returns>
    static member ReadLogDataSector ( data : byte[] ) ( offset : uint32 ) ( seqNum : uint64 ) : byte[] =
        if offset >= 0x80000000u || data.Length - ( int32 offset ) < 4096 then
            Array.empty
        else
            let signeture = ByteFunc.ReadU32BE data offset
            let sequenceHigh = ByteFunc.ReadU32LE data ( offset + 4u )
            let sequenceLow = ByteFunc.ReadU32LE data ( offset + 4092u )

            let signeture_Check = signeture = 0x64617461u
            let sequenceHigh_Check = sequenceHigh = uint32 ( seqNum >>> 32 )
            let sequenceLow_Check = sequenceLow = uint32 ( seqNum &&& 0xFFFFFFFFUL )
            if not signeture_Check || not sequenceHigh_Check || not sequenceLow_Check then
                Array.empty
            else
                data.[ int32 offset + 8 .. int32 offset + 4091 ]

    /// <summary>
    ///  Read log descriptor.
    /// </summary>
    /// <param name="data">
    ///  Log data of the loaded VHDX file.
    /// </param>
    /// <param name="offset">
    ///  Offset in data.
    /// </param>
    /// <param name="dataDescCount">
    ///  Index number of data descriptors.
    /// </param>
    /// <param name="seqNum">
    ///  Sequence number of the log entry.
    /// </param>
    /// <returns>
    ///  Retrieved log descriptor.
    ///  If there is an error in the data, None is returned.
    /// </returns>
    static member ReadLogDescriptor ( data : byte[] ) ( offset : uint32 ) ( dataDescCount : uint32 ) ( seqNum : uint64 ) : LogDescriptor option =
        if offset >= 0x80000000u || data.Length - ( int32 offset ) < 32 then
            None
        else
            let signeture = ByteFunc.ReadU32BE data offset

             // Zero descriptor
            if signeture = 0x7A65726Fu then
                let zeroLength = ByteFunc.ReadU64LE data ( offset + 8u )
                let fileOffset = ByteFunc.ReadU64LE data ( offset + 16u )
                let sequenceNumber = ByteFunc.ReadU64LE data ( offset + 24u )

                let zeroLength_Check = ( zeroLength &&& 0x0000000000000FFFUL ) = 0UL
                let fileOffset_Check = ( fileOffset &&& 0x0000000000000FFFUL ) = 0UL
                let sequenceNumber_Check = seqNum = sequenceNumber
                if zeroLength_Check && fileOffset_Check && sequenceNumber_Check then
                    {
                        ZeroSignature = signeture;
                        ZeroLength = zeroLength;
                        FileOffset = fileOffset;
                        SequenceNumber = sequenceNumber;
                    }
                    |> LogDescriptor.Zero
                    |> Some
                else
                    None

            // Data descriptor
            elif signeture = 0x64657363u then
                let trailingBytes = data.[ int32 offset + 4 .. int32 offset + 7 ]
                let leadingBytes = data.[ int32 offset + 8 .. int32 offset + 15 ]
                let fileOffset = ByteFunc.ReadU64LE data ( offset + 16u )
                let sequenceNumber = ByteFunc.ReadU64LE data ( offset + 24u )

                let fileOffset_Check = ( fileOffset &&& 0x0000000000000FFFUL ) = 0UL
                let sequenceNumber_Check = seqNum = sequenceNumber
                if fileOffset_Check && sequenceNumber_Check then
                    {
                        DataSignature = signeture;
                        TrailingBytes = trailingBytes;
                        LeadingBytes = leadingBytes;
                        FileOffset = fileOffset;
                        SequenceNumber = sequenceNumber;
                        ddIndex = dataDescCount;
                    }
                    |> LogDescriptor.Data
                    |> Some
                else
                    None
            else
                None

    /// <summary>
    ///  Read log entry
    /// </summary>
    /// <param name="logData">
    ///  Log data of the loaded VHDX file.
    /// </param>
    /// <param name="pos">
    ///  Offset in logData.
    /// </param>
    /// <param name="headerLogGuid">
    ///  Log Guid value in the header.
    /// </param>
    /// <returns>
    ///  Retrieved log entry value, or None.
    /// </returns>
    static member ReadLogEntry ( logData : byte[] ) ( pos : uint32 ) ( headerLogGuid : Guid ) : LogEntry option =

        // The log data length should be in units of 1MB,
        // and the starting position should be in units of 4KB.
        if logData.Length <= 0 then
            raise <| VhdxMediaException( sprintf "The log data length must not be empty." )
        if ( logData.Length &&& 0x000FFFFF ) <> 0 then
            raise <| VhdxMediaException( sprintf "The log data length must be in units of 1MB. Length=%d" logData.Length )
        if ( pos &&& 0x00000FFFu ) <> 0u then
            raise <| VhdxMediaException( sprintf "The log sequence start position msut be in 4KB units. Position=%d" pos )

        let wpos = pos % ( uint32 logData.Length )  // wraparound

        // Retrieve each item in the entry header.
        let signature = ByteFunc.ReadU32BE logData wpos
        let checksum = ByteFunc.ReadU32LE logData ( wpos + 4u )
        let entryLength = ByteFunc.ReadU32LE logData ( wpos + 8u )
        let tail = ByteFunc.ReadU32LE logData ( wpos + 12u )
        let sequenceNumber = ByteFunc.ReadU64LE logData ( wpos + 16u )
        let descriptorCount = ByteFunc.ReadU32LE logData ( wpos + 24u )
        let logGuid = ByteFunc.ReadGuid logData ( wpos + 32u );
        let flushedFileOffset = ByteFunc.ReadU64LE logData ( wpos + 48u )
        let lastFileOffset = ByteFunc.ReadU64LE logData ( wpos + 56u )

        // Verify whether the signature is correct.
        let signature_Check = signature = 0x6C6F6765u

        // Verify whether the entry length is correct.
        let entryLength_Check =
            ( int32 entryLength ) > 0 && int32 entryLength <= logData.Length && ( entryLength &&& 0x00000FFFu ) = 0u

        // Verify whether the tail is correct.
        let tail_Check = ( int32 tail ) >= 0 && int32 tail < logData.Length && ( tail &&& 0x00000FFFu ) = 0u

        // Verify whether the number of descriptors is correct.
        let descriptorCount_Check = ( int32 descriptorCount ) >= 0 && ( 64u + descriptorCount * 32u ) <= uint32 entryLength

        // Check if the log GUID is equal to the one in the header.
        let logGuid_Check = logGuid = headerLogGuid

        // Verify whether the flushed file offset is correct.
        let flushedFileOffset_Check = ( flushedFileOffset &&& 0x00000000000FFFFFUL ) = 0UL && ( flushedFileOffset <= 0x400000000000UL )

        // Verify whether the last file offset is correct.
        let lastFileOffset_Check = ( lastFileOffset &&& 0x00000000000FFFFFUL ) = 0UL && ( lastFileOffset <= 0x400000000000UL )

        if not signature_Check || not entryLength_Check ||
                not tail_Check || not descriptorCount_Check || not logGuid_Check ||
                not flushedFileOffset_Check || not lastFileOffset_Check then
            None
        else
            // Retrieve all log entry data
            let logEntryData = Array.zeroCreate<byte>( int32 entryLength )
            for i = 0 to int32 ( entryLength / 4096u ) - 1 do
                let srcidx = ( int32 wpos + i * 4096 ) % logData.Length
                Array.blit logData srcidx logEntryData ( i * 4096 ) 4096

            /// Verify whether the checksum is correct.
            let checksum_Check = VhdxCommons.CheckHeaderChecksum logEntryData checksum
            if not checksum_Check then
                None
            else
                // Retrieve the descriptor
                let rec loop ( idx : uint32 ) ( ddcnt : uint32 ) ( r : LogDescriptor list ) : ( LogDescriptor list * uint32 ) =
                    if idx < descriptorCount then
                        let desc = VhdxReader.ReadLogDescriptor logEntryData ( 64u + idx * 32u ) ddcnt sequenceNumber
                        match desc with
                        | None ->
                            [], 0u  // failed to retrieve the descriptor
                        | Some ( LogDescriptor.Data _ ) ->
                            loop ( idx + 1u ) ( ddcnt + 1u ) ( desc.Value :: r )
                        | Some ( LogDescriptor.Zero _ ) ->
                            loop ( idx + 1u ) ddcnt ( desc.Value :: r )
                    else
                        ( List.rev r ), ddcnt
                let logDescriptors, dataDescCount = loop 0u 0u []
                if logDescriptors.Length <> int32 descriptorCount then
                    None
                else
                    // Identify the starting position of the data sector.
                    let dataSectorPos =
                        let a = 64u + descriptorCount * 32u
                        ( ( a + 4095u ) / 4096u ) * 4096u

                    // Find the number of data sectors.
                    let dataSectorCount = ( entryLength - dataSectorPos ) / 4096u

                    if dataSectorCount <> dataDescCount then
                        None
                    else
                        // Retrieve the data sector
                        let dataSectores =
                            if dataSectorCount > 0u then [
                                for i in 0u .. dataSectorCount - 1u do
                                    let d = VhdxReader.ReadLogDataSector logEntryData ( dataSectorPos + i * 4096u ) sequenceNumber
                                    if d.Length = 4084 then d
                            ]
                            else List.Empty
                        if dataSectores.Length <> int32 dataSectorCount then
                            None
                        else
                            {
                                Signature = signature;
                                Checksum = checksum;
                                EntryLength = uint32 entryLength;
                                Tail = uint32 tail;
                                SequenceNumber = sequenceNumber;
                                DescriptorCount = uint32 descriptorCount;
                                LogGuid = logGuid;
                                FlushedFileOffset = flushedFileOffset;
                                LastFileOffset = lastFileOffset;
                                Descriptors = logDescriptors;
                                DataSectors = dataSectores;
                            }
                            |> Some

    /// <summary>
    ///  Read Active Log Sequense
    /// </summary>
    /// <param name="logData">
    ///  Log data of the loaded VHDX file.
    /// </param>
    /// <param name="headerLogGuid">
    ///  Log Guid value in the header.
    /// </param>
    /// <returns>
    ///  Retrieved log entry value list.
    /// </returns>
    static member ReadActiveLogSequense ( logData : byte[] ) ( headerLogGuid : Guid ) : LogEntry list =

        if logData.Length <= 0 then
            raise <| VhdxMediaException( sprintf "The log data length must not be empty." )
        if ( logData.Length &&& 0x000FFFFF ) <> 0 then
            raise <| VhdxMediaException( sprintf "The log data length must be in units of 1MB. Length=%d" logData.Length )
        let logDataLen = uint32 logData.Length

        let rec getCurrentSeq ( pos : uint32 ) ( acc : LogEntry list ) =
            match VhdxReader.ReadLogEntry logData pos headerLogGuid with
            | Some x ->
                match acc with
                | h :: _ ->
                    if h.SequenceNumber + 1UL = x.SequenceNumber && h.Tail = x.Tail then
                        getCurrentSeq ( pos + x.EntryLength ) ( x :: acc )
                    else
                        acc |> List.rev
                | [] ->
                    getCurrentSeq ( pos + x.EntryLength ) ( x :: acc )
            | None ->
                acc |> List.rev

        let rec getActiveSeq ( activeSeq : LogEntry list ) ( curTail : uint32 ) : LogEntry list =

            // Read current entry
            let curSeq = getCurrentSeq curTail []

            // Check whether the Tail of each entry falls within the sequence length range from curTail.
            let SeqTotalLen = curSeq |> List.sumBy _.EntryLength
            let r =
                curSeq
                |> List.exists ( fun itr -> itr.Tail < curTail || itr.Tail >= curTail + SeqTotalLen )

            let nextActiveSeq, nextCurTail =
                if curSeq.Length = 0 || r then
                    ( activeSeq, ( ( curTail + 4096u ) % logDataLen ) )
                elif activeSeq.Length = 0 then
                    // If the active sequence is empty, set the retrieved sequence as the active sequence.
                    ( curSeq, ( ( curTail + SeqTotalLen ) % logDataLen ) )
                else
                    // The current entry appears to be correct.
                    let nas =
                        if activeSeq.[0].SequenceNumber < curSeq.[0].SequenceNumber then
                            curSeq
                        else
                            activeSeq
                    ( nas, ( ( curTail + SeqTotalLen ) % logDataLen ) )

            if nextCurTail <= curTail then
                nextActiveSeq
            else
                getActiveSeq nextActiveSeq nextCurTail

        getActiveSeq [] 0u

    /// <summary>
    ///  Read data from a specified area of ​​the file, while reflecting updates from the log.
    /// </summary>
    /// <param name="log">
    ///  log data.
    /// </param>
    /// <param name="fa">
    ///  File accessor of the VHDX file.
    /// </param>
    /// <param name="offset">
    ///  The starting position of the range to attempt to acquire data.
    ///  Must be multiple of 4KB.
    /// </param>
    /// <param name="length">
    ///  Data length to retrieve. Must be multiple of 4KB.
    /// </param>
    /// <returns>
    ///  Retrieved data.
    /// </returns>
    static member ReadBytesWithLog
            ( log : LogEntry list )
            ( lastFileSize : uint64 )
            ( fa : FileAccessor )
            ( offset : uint64 )
            ( length : uint32 ) : Task<byte[]> =
        task {
            if offset &&& 0x0000000000000FFFUL <> 0UL then
                raise <| VhdxMediaException( sprintf "The offset(%d) must be a multiple of 4 KB." offset )
            if length &&& 0x00000FFFu <> 0u then
                raise <| VhdxMediaException( sprintf "The length(%d) must be a multiple of 4 KB." length )

            if length = 0u then
                return [||]
            else

                // Read from the file.
                let buf = Array.zeroCreate<byte>( int32 length )
                do! fa.ReadWithPseudoLimit lastFileSize offset ( ArraySegment buf )
                // Reflect updates from the log.
                for itrLE in log do
                    for itrDE in itrLE.Descriptors do
                        match itrDE with
                        | LogDescriptor.Data x ->
                            if offset <= x.FileOffset && x.FileOffset < offset + uint64 length then
                                let dstPos = x.FileOffset - offset |> int32
                                Array.blit x.LeadingBytes 0 buf dstPos 8
                                Array.blit itrLE.DataSectors.[ int32 x.ddIndex ] 0 buf ( dstPos + 8 ) 4084
                                Array.blit x.TrailingBytes 0 buf ( dstPos + 4092 ) 4
                        | LogDescriptor.Zero x ->
                            let startIdx = max offset x.FileOffset
                            let endIdx = min ( offset + uint64 length ) ( x.FileOffset + uint64 x.ZeroLength )
                            if endIdx > startIdx then
                                let targetIndex = startIdx - offset |> int32
                                let targetLength = endIdx - startIdx |> int32
                                Array.fill buf targetIndex targetLength 0uy
                return buf
        }

    /// <summary>
    ///  Read Region Table.
    /// </summary>
    /// <param name="data">
    ///  Region table data of the loaded VHDX file.
    /// </param>
    /// <param name="fileLen">
    ///  VHDX file length.
    /// </param>
    /// <returns>
    ///  Retrieved region table data, or None.
    /// </returns>
    static member ReadRegionTable ( data : byte[] ) ( fileLen : uint64 ) : RegionTable option =

        if data.Length <> 65536 then
            raise <| VhdxMediaException( "The region table must be 64KB length." )

        // Interpretation of the region table header
        let signature = ByteFunc.ReadU32BE data 0u
        let checksum = ByteFunc.ReadU32LE data 4u
        let entryCount = ByteFunc.ReadU32LE data 8u
        let signature_Check = signature = 0x72656769u
        let checksum_Check = VhdxCommons.CheckHeaderChecksum data checksum
        let entryCount_Check = 1u <= entryCount && entryCount <= 2047u

        if not signature_Check || not checksum_Check || not entryCount_Check then
            None
        else
            // Interpretation of Region table entries.
            let entries = [
                for i in 0u .. entryCount - 1u do
                    let entryOffset = 16u + i * 32u
                    let guid = ByteFunc.ReadGuid data entryOffset
                    let fileOffsetBytes = ByteFunc.ReadU64LE data ( entryOffset + 16u )
                    let lengthBytes = ByteFunc.ReadU32LE data ( entryOffset + 24u )
                    let required = ByteFunc.ReadU32LE data ( entryOffset + 28u )

                    let fileOffsetBytes_Check =
                        ( fileOffsetBytes &&& 0xFFFFFUL ) = 0UL && fileOffsetBytes >= 0x100000UL && fileOffsetBytes < 0x400000000000UL
                    let lengthBytes_Check1 = ( lengthBytes &&& 0xFFFFFu ) = 0u && lengthBytes >= 0x100000u && lengthBytes < 0x80000000u
                    let lengthBytes_Check2 =
                        let w = fileOffsetBytes + uint64 lengthBytes
                        w <= 0x400000000000UL && w <= fileLen

                    if fileOffsetBytes_Check && lengthBytes_Check1 && lengthBytes_Check2 then
                        yield {
                            Guid = guid;
                            FileOffset = fileOffsetBytes;
                            Length = lengthBytes;
                            Required = required = 1u;
                        }
            ]

            // Check if there is any overlap in the regions.
            let entries_Check =
                entries
                |> List.sortBy _.FileOffset
                |> List.windowed 2
                |> List.exists ( fun itr ->
                    Functions.CheckOverlap_uint64 itr.[0].FileOffset ( uint64 itr.[0].Length ) itr.[1].FileOffset ( uint64 itr.[1].Length )
                )
                |> not

            let guid_check =
                entries
                |> List.distinctBy _.Guid
                |> List.length
                |> (=) entries.Length

            if entries.Length <> int32 entryCount || not entries_Check || not guid_check then
                None
            else
                {
                    Signature = signature;
                    Checksum = checksum;
                    EntryCount = entryCount;
                    Entries = entries;
                }
                |> Some

    /// <summary>
    ///  Read metadata area.
    /// </summary>
    /// <param name="data">
    ///  Metadata table data of the loaded VHDX file.
    /// </param>
    /// <returns>
    ///  Retrieved metadata information, or None.
    /// </returns>
    static member ReadMetadata ( data : byte[] ) : VirtualDiskInfo =

        if data.Length < 0x00100000 then
            raise <| VhdxMediaException( "The metadata region must be at least 1 MB." )
        if data.Length &&& 0x000FFFFF <> 0 then
            raise <| VhdxMediaException( "The metadata region must be a multiple of 1 MB." )

        let signature = ByteFunc.ReadU64BE data 0u        // signature
        let mtEntryCount = ByteFunc.ReadU16LE data 10u    // Entry count

        if signature <> 0x6D65746164617461UL then
            let msg = sprintf "The signatures in the metadata table do not match. Signature=0x%016X" signature
            raise <| VhdxMediaException( msg )
        if mtEntryCount <= 0us || mtEntryCount > 2047us then
            let msg = sprintf "The number of metadata entries is invalid. Count=%d" mtEntryCount
            raise <| VhdxMediaException( msg )

        // Metadata entries
        let metadataItems =
            [
                for i in 0u .. uint32 mtEntryCount - 1u do
                    let eo = 32u + i * 32u
                    let itemId = ByteFunc.ReadGuid data eo
                    let offset = ByteFunc.ReadU32LE data ( eo + 16u );
                    let length = ByteFunc.ReadU32LE data ( eo + 20u );
                    let b = data.[ int32 eo + 24 ]
                    let isUser = ( b &&& 0x01uy ) <> 0uy
                    let isVirtualDisk = ( b &&& 0x02uy ) <> 0uy
                    let isRequired = ( b &&& 0x04uy ) <> 0uy

                    if ( offset = 0u && length = 0u ) then  // It's OK if both the offset and length are 0.
                        yield {
                            ItemId = itemId;
                            Offset = offset;
                            Length = length;
                            IsUser = isUser;
                            IsVirtualDisk = isVirtualDisk;
                            IsRequired = isRequired;
                            Data = Array.empty;
                        }
                    elif offset < 0x10000u ||                           // The offset must be 64KB or more.
                            length < 1u ||                              // Length must be 1 byte or more
                            offset + length < offset ||                 // Arithmetic overflow must not occur.
                            uint32 data.Length < offset + length ||     // The entire area belongs to the metadata area.
                            0x100000u < length then                     // Length must be 1MB or less
                        ()
                    else
                        yield {
                            ItemId = itemId;
                            Offset = offset;
                            Length = length;
                            IsUser = isUser;
                            IsVirtualDisk = isVirtualDisk;
                            IsRequired = isRequired;
                            Data = data.[ int32 offset .. int32 offset + int32 length - 1 ];
                        }
            ]
        if metadataItems.Length <> int32 mtEntryCount then
            let msg = sprintf "There are invalid metadata entry. Expected=%d, Retrieved=%d" mtEntryCount metadataItems.Length
            raise <| VhdxMediaException( msg )

        let userEntCount =
            metadataItems
            |> List.sumBy ( fun itr -> if itr.IsUser then 1 else 0 )
        if 1024 < userEntCount then
            let msg = sprintf "The number of user entries is incorrect. Count=%d" userEntCount
            raise <| VhdxMediaException( msg )

        let duplicate_Check =
            metadataItems
            |> Seq.filter ( fun itr -> itr.Length > 0u )
            |> Seq.sortBy _.Offset
            |> Seq.windowed 2
            |> Seq.exists ( fun itr ->
                Functions.CheckOverlap_uint32 itr.[0].Offset itr.[0].Length itr.[1].Offset itr.[1].Length
            )
            |> not
        if not duplicate_Check then
            raise <| VhdxMediaException( "There are metadata items with overlapping ranges." )

        let itemID_Check1 =
            metadataItems
            |> Seq.filter _.IsUser
            |> Seq.distinctBy _.ItemId
            |> Seq.length
            |> (=) userEntCount
        if not itemID_Check1 then
            raise <| VhdxMediaException( "There are items with duplicate ItemIDs among the items where IsUser is true." )

        let itemID_Check2 =
            metadataItems
            |> Seq.filter ( _.IsUser >> not )
            |> Seq.distinctBy _.ItemId
            |> Seq.length
            |> (=) ( metadataItems.Length - userEntCount )
        if not itemID_Check2 then
            raise <| VhdxMediaException( "There are items with duplicate ItemIDs among the items where IsUser is false." )

        let required_Check =
            let knownIDs = [|
                VhdxCommons.METADATA_FILE_PARAM;
                VhdxCommons.METADATA_VIRT_DISK_SIZE;
                VhdxCommons.METADATA_VIRT_DISK_ID;
                VhdxCommons.METADATA_LOGI_SECTOR_SIZE;
                VhdxCommons.METADATA_PHY_SECTOR_SIZE;
                VhdxCommons.METADATA_PARENT_LOC;
            |]
            metadataItems
            |> Seq.choose ( fun itr -> if itr.IsRequired then Some itr.ItemId else None )
            |> Seq.except knownIDs
            |> Seq.toArray
            |> Seq.isEmpty
        if not required_Check then
            raise <| VhdxMediaException( "There are unknown item for which IsRequired is true." )

        // Retrieve file parameters
        let fileParamItem =
            metadataItems
            |> List.tryFind ( fun m -> m.ItemId = VhdxCommons.METADATA_FILE_PARAM )
        if fileParamItem.IsNone then
            raise <| VhdxMediaException( "Metadata item(file parameter) missing" )
        if fileParamItem.Value.Length <> 8u then
            raise <| VhdxMediaException( "Invalid Length of metadata item(file parameter)." )
        let payloadBlockSize = ByteFunc.ReadU32LE fileParamItem.Value.Data 0u
        let leaveBlockAllocated = ( fileParamItem.Value.Data.[4] &&& 0x01uy ) = 0x01uy
        let hasParent = ( fileParamItem.Value.Data.[4] &&& 0x02uy ) = 0x02uy

        if payloadBlockSize < 0x100000u ||      // 1MB or more
            0x10000000u < payloadBlockSize ||   // 256MB or less
            ( payloadBlockSize &&& ( payloadBlockSize - 1u ) ) <> 0u then   // Powers of 2
            let msg = sprintf "Incorrect payload block size. Size=%d" payloadBlockSize
            raise <| VhdxMediaException( msg )

        // Retrieve the virtual disk size.
        let diskSizeItem =
            metadataItems
            |> List.tryFind ( fun m -> m.ItemId = VhdxCommons.METADATA_VIRT_DISK_SIZE )
        if diskSizeItem.IsNone then
            raise <| VhdxMediaException( "Metadata item(virtual disk size) missing" )
        if diskSizeItem.Value.Length <> 8u then
            let msg = sprintf "Length of metadata item(virtual disk size) is invalid. Length=%d" diskSizeItem.Value.Length
            raise <| VhdxMediaException( msg )
        let virtualDiskSize = ByteFunc.ReadU64LE diskSizeItem.Value.Data 0u

        if 0x400000000000UL < virtualDiskSize then
            let msg = sprintf "The virtual disk size(%d) is too large." virtualDiskSize
            raise <| VhdxMediaException( msg )
        if virtualDiskSize = 0UL then
            let msg = sprintf "The virtual disk size(%d) is too small." virtualDiskSize
            raise <| VhdxMediaException( msg )

        // Retrieve the virtual disk ID
        let diskIDItem =
            metadataItems
            |> List.tryFind ( fun m -> m.ItemId = VhdxCommons.METADATA_VIRT_DISK_ID )
        if diskIDItem.IsNone then
            raise <| VhdxMediaException( "Metadata item(virtual disk ID) missing." )
        if diskIDItem.Value.Length <> 16u then
            let msg = sprintf "Length of metadata item(virtual disk ID) is invalid. Length=%d" diskIDItem.Value.Length
            raise <| VhdxMediaException( msg )
        let VirtualDiskId = ByteFunc.ReadGuid diskIDItem.Value.Data 0u

        // Retrieve logical sector size.
        let logiSecSizeItem =
            metadataItems
            |> List.tryFind ( fun m -> m.ItemId = VhdxCommons.METADATA_LOGI_SECTOR_SIZE )
        if logiSecSizeItem.IsNone then
            raise <| VhdxMediaException( "Metadata item(logical sector size) missing." )
        if logiSecSizeItem.Value.Length <> 4u then
            let msg = sprintf "Length of metadata item(logical sector size) is invalid. Length=%d" logiSecSizeItem.Value.Length
            raise <| VhdxMediaException( msg )
        let logicalSectorSize = ByteFunc.ReadU32LE logiSecSizeItem.Value.Data 0u

        if logicalSectorSize <> 512u && logicalSectorSize <> 4096u then
            let msg = sprintf "Incorrect logical sector size. Size=%d" logicalSectorSize
            raise <| VhdxMediaException( msg )
        if virtualDiskSize % uint64 logicalSectorSize <> 0UL then
            let msg = sprintf "The virtual disk size is not a multiple of the logical sector size. Disk=%d, Sector=%d" virtualDiskSize logicalSectorSize
            raise <| VhdxMediaException( msg )

        // Retrieve the physical sector size.
        let physSecSizeItem =
            metadataItems
            |> List.tryFind ( fun m -> m.ItemId = VhdxCommons.METADATA_PHY_SECTOR_SIZE )
        if physSecSizeItem.IsNone then
            raise <| VhdxMediaException( "Metadata item(physical sector size) missing" )
        if physSecSizeItem.Value.Length <> 4u then
            let msg = sprintf "Length of metadata item(physical sector size) is invalid. Length=%d" physSecSizeItem.Value.Length
            raise <| VhdxMediaException( msg )
        let physicalSectorSize = ByteFunc.ReadU32LE physSecSizeItem.Value.Data 0u

        if physicalSectorSize <> 512u && physicalSectorSize <> 4096u then
            let msg = sprintf "Incorrect physical sector size. Size=%d" physicalSectorSize
            raise <| VhdxMediaException( msg )

        // Retrieve the parent locator
        let parentLocator =
            if hasParent then
                let parLocItem =
                    metadataItems
                    |> List.tryFind ( fun m -> m.ItemId = VhdxCommons.METADATA_PARENT_LOC )
                if parLocItem.IsNone then
                    raise <| VhdxMediaException( "Metadata item(parent locator) missing" )
                if parLocItem.Value.Length < 20u then
                    let msg = sprintf "Length of metadata item(parent locator) is invalid. Length=%d" parLocItem.Value.Length
                    raise <| VhdxMediaException( msg )
                let locatorType = ByteFunc.ReadGuid parLocItem.Value.Data 0u

                if locatorType <> VhdxCommons.METADATA_PARENT_LOC_VHDX then
                    let msg = sprintf "The type of metadata item (parent locator) is unknown. Locator Type=%s" ( locatorType.ToString() )
                    raise <| VhdxMediaException( msg )
                let keyValueCount = ByteFunc.ReadU16LE parLocItem.Value.Data 18u
                if ( parLocItem.Value.Length < 20u + uint32 keyValueCount * 12u ) || keyValueCount = 0us then
                    let msg = sprintf "The number of metadata item(parent locator) is invalid. Count=%d" keyValueCount
                    raise <| VhdxMediaException( msg )
                let data = parLocItem.Value.Data
                let dlen = data.Length |> uint32
                let parLocEntry = [
                    for i in 0u .. uint32 keyValueCount - 1u do
                        let wpos = 20u + i * 12u
                        let keyOffset = ByteFunc.ReadU32LE data wpos
                        let valueOffset = ByteFunc.ReadU32LE data ( wpos + 4u )
                        let keyLength = ByteFunc.ReadU16LE data ( wpos + 8u )
                        let valueLength = ByteFunc.ReadU16LE data ( wpos + 10u )

                        if keyOffset = 0u || valueOffset = 0u || keyLength = 0us || valueLength = 0us ||
                            dlen < keyOffset + uint32 keyLength ||
                            dlen < valueOffset + uint32 valueLength ||
                            ( int32 keyOffset ) <= 0 || ( int32 valueOffset ) <= 0 then
                                ()
                        else
                            let lpkey =
                                data.[ int32 keyOffset .. int32 keyOffset + int32 keyLength - 1 ]
                                |> Encoding.Unicode.GetString
                                |> _.ToLower()
                            let lpval =
                                data.[ int32 valueOffset .. int32 valueOffset + int32 valueLength - 1 ]
                                |> Encoding.Unicode.GetString

                            yield ( lpkey, lpval )
                ]
                if parLocEntry.Length <> int32 keyValueCount then
                    let msg = sprintf "There are invalid metadata item(Parent locator). Expected=%d, Retrieved=%d" keyValueCount parLocEntry.Length
                    raise <| VhdxMediaException( msg )
                let dupCheck =
                    parLocEntry
                    |> Seq.distinctBy fst
                    |> Seq.length
                    |> (=) parLocEntry.Length
                if not dupCheck then
                    raise <| VhdxMediaException( "parent locator key must be unique." )
                let m = parLocEntry |> Map
                if m.ContainsKey "parent_linkage2" then
                    raise <| VhdxMediaException( "parent_linkage2 key must not be present in parent locator." )
                if m.ContainsKey "parent_linkage" |> not then
                    raise <| VhdxMediaException( "Missing parent_linkage in parent locator." )
                let r, _ = Guid.TryParse m.[ "parent_linkage" ]
                if not r then
                    raise <| VhdxMediaException( "Invalid format of parent_linkage in parent locator." )
                let pathCheck =
                    [| "relative_path"; "volume_path"; "absolute_win32_path"; |]
                    |> Array.exists m.ContainsKey
                if not pathCheck then
                    let msg = "parent locator does not contain relative_path, volume_path, or absolute_win32_path."
                    raise <| VhdxMediaException( msg )
                m
            else
                Map.empty

        {
            PayloadBlockSize = payloadBlockSize;
            LeaveBlockAllocated = leaveBlockAllocated;
            HasParent = hasParent;
            VirtualDiskSize = virtualDiskSize;
            VirtualDiskId = VirtualDiskId;
            LogicalSectorSize = if logicalSectorSize = 512u then BS_512 else BS_4096;
            PhysicalSectorSize = if physicalSectorSize = 512u then BS_512 else BS_4096;
            ParentLocator = parentLocator;
        }

    /// <summary>
    ///  Get payload block entries from BAT.
    /// </summary>
    /// <param name="batData">
    ///  Block allocation table data from VHDX file.
    /// </param>
    /// <param name="chunkRatio">
    ///  Chunk ratio.
    /// </param>
    /// <param name="pbIndex">
    ///  Index of payload BAT entry.
    /// </param>
    /// <returns>
    ///  Retrieved payload BAT Entry.
    /// </returns>
    static member GetPayloadBlockEntry ( batData : byte[] ) ( chunkRatio : uint64 ) ( pbIndex : uint64 ) : PayloadBATEntry =
        let idx = ( pbIndex / chunkRatio ) * ( chunkRatio + 1UL ) + ( pbIndex % chunkRatio )
        let entry = ByteFunc.ReadU64LE batData ( uint32 idx * 8u )
        let state, fileOffset =
            let flag = entry &&& 0x0000000000000007UL
            match flag with
            | 0UL ->
                BatEntryStatePB.PayloadNotPresent, 0UL
            | 1UL ->
                BatEntryStatePB.PayloadUndefined, 0UL
            | 2UL ->
                BatEntryStatePB.PayloadZero, 0UL
            | 3UL ->
                BatEntryStatePB.PayloadUnapped, 0UL
            | 6UL ->
                BatEntryStatePB.PayloadFullyPresent, ( entry &&& 0xFFFFFFFFFFFFFFF8UL )
            | 7UL ->
                BatEntryStatePB.PayloadPartiallyPresent, ( entry &&& 0xFFFFFFFFFFFFFFF8UL )
            | _ ->
                let msg = "A reserved payload BAT entry state value was specified."
                raise <| VhdxMediaException( msg )

        if state = BatEntryStatePB.PayloadFullyPresent || state = BatEntryStatePB.PayloadPartiallyPresent then
            if fileOffset &&& 0x00000000000FFFFFUL <> 0UL then
                let msg = "The FileOffset value of the payload BAT entry must be a multiple of 1 MB."
                raise <| VhdxMediaException( msg )
            if fileOffset < 0x100000UL then
                let msg = "The FileOffset value of the payload BAT entry must be at least 1 MB."
                raise <| VhdxMediaException( msg )

        {
            BatEntryIndex = idx;
            State = state;
            FileOffset = fileOffset;
        }

    /// <summary>
    /// Retrieve sector bitmap BAT entries from BAT.
    /// </summary>
    /// <param name="batData">
    ///  Block allocation table data from VHDX file.
    /// </param>
    /// <param name="chunkRatio">
    ///  Chunk ratio.
    /// </param>
    /// <param name="sbbIndex">
    ///  Index of the sector bitmat entry.
    /// </param>
    /// <returns>
    /// pair of status of the sector bitmap and file offset of the sector bitmap data.
    /// </returns>
    static member GetSectorBitmapBlockEntry ( batData : byte[] ) ( chunkRatio : uint64 ) ( sbbIndex : uint64 ) : struct( uint64 * BatEntryStateSB * uint64 ) =
        let idx = sbbIndex * ( chunkRatio + 1UL ) + chunkRatio
        let entry = ByteFunc.ReadU64LE batData ( uint32 idx * 8u )
        let state, fileOffset =
            match entry &&& 0x0000000000000007UL with
            | 0UL ->
                BatEntryStateSB.SectorBitmapNotPresent, 0UL
            | 6UL ->
                let fs = entry &&& 0xFFFFFFFFFFFFFFF8UL
                if fs &&& 0xFFFFFUL <> 0UL then
                    let msg = "The FileOffset value of the sector bitmap BAT entry must be a multiple of 1 MB."
                    raise <| VhdxMediaException( msg )
                if fs < 0x100000UL then
                    let msg = "The FileOffset value of the sector bitmap BAT entry must be at least 1 MB."
                    raise <| VhdxMediaException( msg )
                BatEntryStateSB.SectorBitmapPresent, fs
            | _ ->
                let msg = "A reserved sector bitmap BAT entry state value was specified."
                raise <| VhdxMediaException( msg )

        struct ( idx, state, fileOffset )

    /// <summary>
    ///  Read block allocation table.
    /// </summary>
    /// <param name="log">
    ///  Log information.
    /// </param>
    /// <param name="fs">
    ///  File stream of VHDX file.
    /// </param>
    /// <param name="batRegion">
    ///  Location where the BAT table is recorded.
    /// </param>
    /// <param name="virtualDiskInfo">
    ///  metadata information.
    /// </param>
    /// <returns>
    ///  Retrieved BAT entries.
    /// </returns>
    static member ReadBat
        ( log : LogEntry list )
        ( lastFileSize : uint64 )
        ( fa : FileAccessor )
        ( batRegion : RegionEntry )
        ( virtualDiskInfo : VirtualDiskInfo )
        : Task<BatEntries> =
        task {
            let! fileData = VhdxReader.ReadBytesWithLog log lastFileSize fa batRegion.FileOffset batRegion.Length
            let chunkSize = 0x800000UL * Blocksize.toUInt64 virtualDiskInfo.LogicalSectorSize
            let chunkRatio = chunkSize / uint64 virtualDiskInfo.PayloadBlockSize
            let payloadBlockCount = Functions.CeilDiv virtualDiskInfo.VirtualDiskSize ( uint64 virtualDiskInfo.PayloadBlockSize )
            let sectorBitmapBlockCount = Functions.CeilDiv payloadBlockCount chunkRatio
            let batEntryCount =
                if not virtualDiskInfo.HasParent then
                    payloadBlockCount + ( ( payloadBlockCount - 1UL ) / chunkRatio )
                else
                    sectorBitmapBlockCount * ( chunkRatio + 1UL )

            if uint64( fileData.Length / 8 ) < batEntryCount then
                let msg = sprintf "The BAT entry has insufficient data length. Length=%d, EntryCount=%d" fileData.Length batEntryCount
                raise <| VhdxMediaException( fa.FileName, msg )

            // Read payload BAT entries
            let payloads =
                Array.init ( int32 payloadBlockCount ) ( fun i ->
                    let pbe = VhdxReader.GetPayloadBlockEntry fileData chunkRatio ( uint64 i )
                    if pbe.State = BatEntryStatePB.PayloadFullyPresent || pbe.State = BatEntryStatePB.PayloadPartiallyPresent then
                        if lastFileSize <= pbe.FileOffset ||
                            lastFileSize < pbe.FileOffset + uint64 virtualDiskInfo.PayloadBlockSize ||
                            pbe.FileOffset + uint64 virtualDiskInfo.PayloadBlockSize < pbe.FileOffset then
                                raise <| VhdxMediaException( "Invalid file offset in the payload BAT entry." )
                    pbe
                )

            // Read sector bitmap blocks
            let sectorBitmapBlock = Array.zeroCreate<SectorBitmapBATEntry>( int sectorBitmapBlockCount )
            for i in 0UL .. sectorBitmapBlockCount - 1UL do
                if not virtualDiskInfo.HasParent then
                    // For dynamic or fixed VHDX files, the final sector bitmap block BAT entry is not recorded on the media.
                    // Since no sector bitmap is allocated in this case, the reading of the sector bitmap block BAT entry is skipped.
                    sectorBitmapBlock.[ int i ] <- {
                        BatEntryIndex = i * ( chunkRatio + 1UL ) + chunkRatio;
                        SBState = BatEntryStateSB.SectorBitmapNotPresent;
                        FileOffset = 0UL;
                        Bitmap = Array.empty;
                    }
                else
                    let struct( idx, stat, pos ) = VhdxReader.GetSectorBitmapBlockEntry fileData chunkRatio i
                    if stat = BatEntryStateSB.SectorBitmapPresent && ( lastFileSize <= pos || lastFileSize < pos + 0x100000UL || pos + 0x100000UL < pos ) then
                        raise <| VhdxMediaException( "Invalid file offset in the sector bitmap BAT entry." )
                    let! bitmapData =
                        if stat = BatEntryStateSB.SectorBitmapPresent then
                            VhdxReader.ReadBytesWithLog log lastFileSize fa pos 0x100000u
                        else
                            Task.FromResult [||]
                    sectorBitmapBlock.[ int i ] <- {
                        BatEntryIndex = idx;
                        SBState = stat;
                        FileOffset = pos;
                        Bitmap = bitmapData;
                    }
            
            let duplicate_Check =
                let payloads_ol =
                    payloads
                    |> Seq.filter ( fun itr -> itr.FileOffset > 0UL )
                    |> Seq.map ( fun itr -> struct( itr.FileOffset, virtualDiskInfo.PayloadBlockSize ) )
                let sectorBitmapBlock_ol =
                    sectorBitmapBlock
                    |> Seq.filter ( fun itr -> itr.FileOffset > 0UL )
                    |> Seq.map ( fun itr -> struct( itr.FileOffset, 1048576u ) )

                [| payloads_ol; sectorBitmapBlock_ol; |]
                |> Seq.concat
                |> Seq.sortBy ( fun struct( o, _ ) -> o )
                |> Seq.windowed 2
                |> Seq.exists ( fun itr ->
                    let struct( ao, al ) = itr.[0]
                    let struct( bo, bl ) = itr.[1]
                    bo < ( ao + uint64 al )
                )
            if duplicate_Check then
                raise <| VhdxMediaException( "The regions indicated by BAT entries must not overlap." )

            return {
                BATRegionOffset = batRegion.FileOffset;
                BATRegionLength = batRegion.Length;
                ChunkSize = chunkSize;
                ChunkRatio = chunkRatio;
                PayloadBlockCount = payloadBlockCount;
                SectorBitmapBlockCount = sectorBitmapBlockCount;
                BatEntryCount = batEntryCount;
                Payloads = payloads;
                SectorBitmap = sectorBitmapBlock;
            }
        }
