//=============================================================================
// Haruka Software Storage.
// VhdxFileMedia.fs : Defines VHDXMedia class.
// VhdxFileMedia class implement VHDX file block device functionality.
// 

//=============================================================================
// Namespace declaration

namespace Haruka.Media

//=============================================================================
// Import declaration

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open System.Diagnostics

open Haruka.Constants
open Haruka.Commons
open Haruka.IODataTypes
open Haruka.Media.VhdxUtil

//=============================================================================
// Class implementation

/// <summary>
///  VHDXFileMedia class definition.
/// </summary>
/// <param name="m_StatusMaster">
///  Interface of StatusMaster instance.
/// </param>
/// <param name="m_Config">
///  Configuration of this VHDX media
/// </param>
/// <param name="m_Killer">
///  Killer object that notice terminate request to this object.
/// </param>
/// <param name="m_LUN">
///  LUN of LU which access to this media.
/// </param>
/// <param name="m_Multiplicity">
///   Maximum number of simultaneous accesses.
/// </param>
/// <param name="argFileAccessors">
///   FileAccessor objects for reading and writing VHDX files.
/// </param>
/// <param name="argStructures">
///   Structures data for the VHDX files.
/// </param>
/// <param name="m_LogManager">
///   The VHDX log manager object.
/// </param>
/// <param name="m_LogFlushTimer">
///   A timer object that controls the timing for flushing the update log.
/// </param>
/// <param name="m_LogFlushIdleTimeout">
///   Minimum idle time to wait before flushing the update log.
/// </param>
type VhdxFileMedia
    (
        m_StatusMaster : IStatus,
        m_Config : TargetGroupConf.T_VHDXFile,
        m_Killer : IKiller,
        m_LUN : LUN_T,
        m_Multiplicity : uint32,
        argFileAccessors : FileAccessor [],
        argStructures : VhdxStructures [],
        m_LogManager : VhdxLogManager,
        m_LogFlushTimer : IHTimer<unit>,
        m_LogFlushIdleTimeout : int64
    ) as this =

    /// Hash value identify this instance
    let m_ObjID = objidx_me.NewID()

    /// Reader-Writer lock object
    let m_Lock = RWLock()

    /// All of VHDX file accessor objects.
    let mutable m_FileAccessors = argFileAccessors

    /// All of VHDX file structures.
    let mutable m_Structures = argStructures

    /// Tick ​​count at the time of last access
    let mutable m_LastAccessTick = Environment.TickCount64

    /// The block size and the virtual disk size
    /// Since the constructor executes synchronously, there is no need to acquire a lock here.
    /// Therefore, information that does not change during operation is retrieved in advance.
    let m_BlockSize, m_VirtualDiskSize =
        let vdi = m_Structures.[0].VDI
        ( vdi.LogicalSectorSize, vdi.VirtualDiskSize )

    /// Resource counter for read data
    let m_ReadBytesCounter = new ResCounter( Constants.RECOUNTER_SPAN_SEC, Constants.RESCOUNTER_LENGTH_SEC )

    /// Resource counter for written data
    let m_WrittenBytesCounter = new ResCounter( Constants.RECOUNTER_SPAN_SEC, Constants.RESCOUNTER_LENGTH_SEC )

    /// Resource counter for read response time
    let m_ReadTickCounter = new ResCounter( Constants.RECOUNTER_SPAN_SEC, Constants.RESCOUNTER_LENGTH_SEC )

    /// Resource counter for write response time
    let m_WriteTickCounter = new ResCounter( Constants.RECOUNTER_SPAN_SEC, Constants.RESCOUNTER_LENGTH_SEC )

    do
        m_Killer.Add this
        HLogger.Trace( LogID.I_OBJ_INSTANCE_CREATED, fun g ->
            let loginfo = struct( m_ObjID, ValueNone, ValueNone, ValueSome( m_LUN ) )
            let msg = ""
            g.Gen2( loginfo, "VHDXFileMedia", msg )
        )
        m_LogFlushTimer.Start ( this.OnTimer ) ()

    //=========================================================================
    // Interface method


    interface IMedia with

        // --------------------------------------------------------------------
        // Implementation of IComponent.Terminate
        override this.Terminate() : unit =
            let loginfo = struct( m_ObjID, ValueNone, ValueNone, ValueSome( m_LUN ) )
            if HLogger.IsVerbose then
                HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g -> g.Gen1( loginfo, "VHDXFileMedia.Terminate." ) )

            this.CloseAllFiles()
            |> Functions.RunTaskSynchronously   // Due to implementation constraints, the threads here must be synchronized.

            HLogger.Trace( LogID.I_FILE_CLOSED, fun g -> g.Gen1( loginfo, "" ) )

    
        // ------------------------------------------------------------------------
        // Implementation of Initialize method
        override _.Initialize() : unit =
            if HLogger.IsVerbose then
                HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g ->
                    let loginfo = struct( m_ObjID, ValueNone, ValueNone, ValueSome( m_LUN ) )
                    g.Gen1( loginfo, "VHDXFileMedia.Initialize." )
                )
            Volatile.Write( &m_LastAccessTick, Environment.TickCount64 )
            // Nothing to do

        // ------------------------------------------------------------------------
        // Implementation of Closing method
        override _.Closing() : unit =
            let loginfo = struct( m_ObjID, ValueNone, ValueNone, ValueSome( m_LUN ) )
            if HLogger.IsVerbose then
                HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g -> g.Gen1( loginfo, "VHDXFileMedia.Closing." ) )

            this.CloseAllFiles()
            |> Functions.RunTaskSynchronously   // Due to implementation constraints, the threads here must be synchronized.

            HLogger.Trace( LogID.I_FILE_CLOSED, fun g -> g.Gen1( loginfo, "" ) )

        // ------------------------------------------------------------------------
        // Implementation of TestUnitReady method
        override this.TestUnitReady( initiatorTaskTag : ITT_T ) ( source : CommandSourceInfo ) : ASCCd voption =
            if HLogger.IsVerbose then
                HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g ->
                    let loginfo = struct( m_ObjID, ValueSome source, ValueSome initiatorTaskTag, ValueSome( m_LUN ) )
                    g.Gen1( loginfo, "VHDXFileMedia.TestUnitReady." )
                )
            if this.IsOpened() then
                ValueNone
            else
                ValueSome( ASCCd.MEDIUM_NOT_PRESENT )

        // ------------------------------------------------------------------------
        // Implementation of ReadCapacity method
        override _.ReadCapacity( initiatorTaskTag : ITT_T ) ( source : CommandSourceInfo ) : BLKCNT64_T =
            if HLogger.IsVerbose then
                HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g ->
                    let loginfo = struct( m_ObjID, ValueSome source, ValueSome initiatorTaskTag, ValueSome m_LUN )
                    g.Gen1( loginfo, "VHDXFileMedia.ReadCapacity." )
                )
            Functions.CalcBlockCount64 m_VirtualDiskSize m_BlockSize

        // ------------------------------------------------------------------------
        // Implementation of Read method
        override _.Read
            ( initiatorTaskTag : ITT_T )
            ( source : CommandSourceInfo )
            ( argLBA : BLKCNT64_T )
            ( buffer : ArraySegment<byte> )
            : Task<int32> =

            let loginfo = struct( m_ObjID, ValueSome( source ), ValueSome( initiatorTaskTag ), ValueSome( m_LUN ) )
            if HLogger.IsVerbose then
                HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g -> g.Gen1( loginfo, "VHDXFileMedia.Read." ) )

            Volatile.Write( &m_LastAccessTick, Environment.TickCount64 )

            task {
                do! m_Lock.RLock()
                try
                    let sw = new Stopwatch()
                    sw.Start()

                    let allStructures = m_Structures
                    let allFileAccessors = m_FileAccessors
                    let lastIdx = allStructures.Length - 1
                    let curFA = allFileAccessors.[ lastIdx ]
                    let curStr = allStructures.[ lastIdx ]

                    let readBytesLength_u64 = uint64 buffer.Count
                    let blockSize_u64 = Blocksize.toUInt64 m_BlockSize
                    let mediaBlockCount = m_VirtualDiskSize / blockSize_u64

                    let fileSize =
                        if m_Config.WriteProtect then
                            curStr.LastFileSize_AtLoaded
                        else
                            curFA.FileSize

                    // Check specified range is in media.
                    if Functions.CheckAccessRange argLBA readBytesLength_u64 mediaBlockCount blockSize_u64 |> not then
                        let errmsg =
                            sprintf
                                "Out of media capacity. BlockSize=%d, TotalBlockCount=%d, RequestedLBA=%d, RequestedBytesCount=%d"
                                blockSize_u64 mediaBlockCount argLBA buffer.Count
                        HLogger.ACAException( loginfo, SenseKeyCd.ILLEGAL_REQUEST, ASCCd.LOGICAL_BLOCK_ADDRESS_OUT_OF_RANGE, errmsg )
                        raise <| SCSIACAException ( source, true, SenseKeyCd.ILLEGAL_REQUEST, ASCCd.LOGICAL_BLOCK_ADDRESS_OUT_OF_RANGE, errmsg )

                    // Sector count (number of logical blocks to read)
                    let totalSectors = Functions.CeilDiv readBytesLength_u64 blockSize_u64

                    // payload block size and logical sector size for the last (child) file
                    let childPBSize = uint64 curStr.VDI.PayloadBlockSize
                    let secCntInPB = Functions.CeilDiv childPBSize blockSize_u64

                    let ps = PseudoSeqCond< uint64 >( 0UL, ( fun v -> v < totalSectors ) )
                    for sectorsRead in ps do
                        let curLBA = blkcnt_me.ofUInt64 ( blkcnt_me.toUInt64 argLBA + uint64 sectorsRead )

                        // Identify payload block index within child file and sector index inside it
                        let struct( pbIdx, secIdxInPB ) = VhdxCommons.LBAtoPayloadBlockIndex curLBA curStr
                        let secIdx = blkcnt_me.toUInt32 secIdxInPB |> uint64

                        // Determine how many sectors remain in this payload block
                        let remainInPB = secCntInPB - secIdx
                        let remainTotal = totalSectors - sectorsRead
                        let takeSectors = min remainInPB remainTotal

                        match curStr.BAT.Payloads.[ int pbIdx ].State with
                        | PayloadUndefined
                        | PayloadZero
                        | PayloadUnapped ->
                            // Entire payload block range can be zero-filled
                            let bytesToZero = takeSectors * blockSize_u64
                            Array.Clear( buffer.Array, buffer.Offset + int ( sectorsRead * blockSize_u64 ), int bytesToZero )

                        | PayloadFullyPresent ->
                            // All data for this payload exists in child file; read as a single request
                            let pbEntry = curStr.BAT.Payloads.[ int pbIdx ]
                            let posInFile = pbEntry.FileOffset + secIdx * blockSize_u64
                            let bytesToRead = takeSectors * blockSize_u64
                            let dstOffset = buffer.Offset + int ( sectorsRead * blockSize_u64 )
                            do! curFA.ReadWithPseudoLimit fileSize posInFile ( ArraySegment( buffer.Array, dstOffset, int bytesToRead ) )

                        | PayloadNotPresent when ( not curStr.VDI.HasParent ) ->
                            // Entire payload block range can be zero-filled
                            let bytesToZero = takeSectors * blockSize_u64
                            Array.Clear( buffer.Array, buffer.Offset + int ( sectorsRead * blockSize_u64 ), int bytesToZero )

                        | PayloadNotPresent
                        | PayloadPartiallyPresent ->
                            // Must resolve per logical block (may involve parent files)
                            for i in 0UL .. takeSectors - 1UL do
                                let lba = blkcnt_me.ofUInt64 ( blkcnt_me.toUInt64 argLBA + sectorsRead + i )
                                match VhdxCommons.ResolvLBA lba allStructures with
                                | ValueSome( struct( fsidx, fpos ) ) ->
                                    let dstOffset = buffer.Offset + int ( ( sectorsRead + i ) * blockSize_u64 )
                                    let bytesAvail = buffer.Count - dstOffset
                                    let readCount = min ( int blockSize_u64 ) bytesAvail
                                    do! allFileAccessors.[fsidx].ReadWithPseudoLimit fileSize fpos ( ArraySegment( buffer.Array, dstOffset, readCount ) )
                                | _ ->
                                    let dstOffset = buffer.Offset + int ( ( sectorsRead + i ) * blockSize_u64 )
                                    let bytesAvail = buffer.Count - dstOffset
                                    let zeroCount = min ( int blockSize_u64 ) bytesAvail
                                    Array.Clear( buffer.Array, dstOffset, zeroCount )
                        ps.Next( sectorsRead + takeSectors )

                    sw.Stop()
                    let d = DateTime.UtcNow
                    m_ReadBytesCounter.AddCount d ( int64 buffer.Count )
                    m_ReadTickCounter.AddCount d sw.ElapsedTicks

                    do! m_Lock.Release()
                    return buffer.Count

                with
                | :? SCSIACAException ->
                    do! m_Lock.Release()
                    // The log message has already been output.
                    return reraise()

                | _ as x ->
                    do! m_Lock.Release()
                    // Set the ACA state.
                    let errmsg =
                        sprintf "Unexpected VHDX media exception. Filename=%s, Exception=%O, Message=%s"
                                m_Config.FileName ( x.GetType() ) x.Message
                    HLogger.ACAException( loginfo, SenseKeyCd.MEDIUM_ERROR, ASCCd.UNRECOVERED_READ_ERROR, errmsg )
                    return raise <| SCSIACAException ( source, true, SenseKeyCd.MEDIUM_ERROR, ASCCd.UNRECOVERED_READ_ERROR, errmsg )
            }

        // ------------------------------------------------------------------------
        // Implementation of Write method
        override this.Write
            ( initiatorTaskTag : ITT_T )
            ( source : CommandSourceInfo )
            ( argLBA : BLKCNT64_T )
            ( offset : uint64 )
            ( data : ArraySegment<byte> )
            : Task<int32> =

            let loginfo = struct( m_ObjID, ValueSome( source ), ValueSome( initiatorTaskTag ), ValueSome( m_LUN ) )
            if HLogger.IsVerbose then
                HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g -> g.Gen1( loginfo, "VHDXFileMedia.Write." ) )

            // Check read only or not
            if m_Config.WriteProtect then
                let errmsg = "Write protected."
                HLogger.ACAException( loginfo, SenseKeyCd.DATA_PROTECT, ASCCd.WRITE_PROTECTED, errmsg )
                raise <| SCSIACAException ( source, true, SenseKeyCd.DATA_PROTECT, ASCCd.WRITE_PROTECTED, errmsg )

            Volatile.Write( &m_LastAccessTick, Environment.TickCount64 )

            task {
                do! m_Lock.RLock()
                try
                    let sw = new Stopwatch()
                    sw.Start()

                    let allStructures = m_Structures
                    let allFileAccessors = m_FileAccessors
                    let lastIdx = allStructures.Length - 1
                    let curFA = allFileAccessors.[ lastIdx ]
                    let curStr = allStructures.[ lastIdx ]

                    let writeBytesLength_u64 = uint64 data.Count
                    let blockSize_u64 = Blocksize.toUInt64 m_BlockSize
                    let writeStartBytePos = uint64 argLBA * blockSize_u64 + offset
                    let writeStartBlockPos = writeStartBytePos / blockSize_u64 |> blkcnt_me.ofUInt64
                    let writeEndBytePos = writeStartBytePos + writeBytesLength_u64
                    let writeEndBlockPos = Functions.CeilDiv writeEndBytePos blockSize_u64 |> blkcnt_me.ofUInt64
                    let writeBlockLength =
                        if writeBytesLength_u64 = 0UL then
                            blkcnt_me.zero64
                        else
                            writeEndBlockPos - writeStartBlockPos

                    // Check specified range is in media file.
                    if VhdxFileMedia.CheckWriteRange m_VirtualDiskSize blockSize_u64 argLBA offset writeBytesLength_u64 |> not then
                        let errmsg = 
                            sprintf
                                "Out of media capacity. BlockSize=%d, VirtualDiskSize=%d, RequestedLBA=%d, RequestedOffset=%d, RequestedBytesCount=%d"
                                blockSize_u64 m_VirtualDiskSize argLBA offset writeBytesLength_u64
                        HLogger.ACAException( loginfo, SenseKeyCd.ILLEGAL_REQUEST, ASCCd.LOGICAL_BLOCK_ADDRESS_OUT_OF_RANGE, errmsg )
                        raise <| SCSIACAException ( source, true, SenseKeyCd.ILLEGAL_REQUEST, ASCCd.LOGICAL_BLOCK_ADDRESS_OUT_OF_RANGE, errmsg )

                    if this.CheckAlreadyAllocated curStr writeStartBlockPos writeBlockLength |> not then
                        // the payload blocks to be write should be allocate.
                        do! m_Lock.Release()
                        do! m_Lock.WLock()

                        let struct( updatedBAT4K, requiredFileSize ) =
                            VhdxWriter.AllocatePayloadBlock curStr curFA.FileSize writeStartBlockPos writeBlockLength

                        let updatedSB4K =
                            if curStr.VDI.HasParent then
                                VhdxWriter.UpdateSectorBitmap curStr updatedBAT4K writeStartBlockPos writeBlockLength
                                |> Seq.map ( fun itr -> struct( itr.Key, itr.Value ) )
                                |> Seq.toArray
                            else
                                Array.empty

                        do! m_LogManager.UpdateBATEntries curStr ( updatedBAT4K |> Seq.toArray ) requiredFileSize
                        do! m_LogManager.UpdateGenericStructesData curStr updatedSB4K

                    // Write the data to allocated payload blocks.
                    do! VhdxFileMedia.WriteData curFA curStr writeStartBytePos data

                    sw.Stop()
                    let d = DateTime.UtcNow
                    m_WrittenBytesCounter.AddCount d ( int64 data.Count )
                    m_WriteTickCounter.AddCount d sw.ElapsedTicks

                    do! m_Lock.Release()
                    return data.Count

                with
                | :? SCSIACAException ->
                    do! m_Lock.Release()
                    // The log message has already been output.
                    return reraise()

                | _ as x ->
                    do! m_Lock.Release()
                    // Set the ACA state.
                    let errmsg =
                        sprintf "Unexpected VHDX media exception. Filename=%s, Exception=%O, Message=%s"
                                m_Config.FileName ( x.GetType() ) x.Message
                    HLogger.ACAException( loginfo, SenseKeyCd.MEDIUM_ERROR, ASCCd.UNRECOVERED_READ_ERROR, errmsg )
                    return raise <| SCSIACAException ( source, true, SenseKeyCd.MEDIUM_ERROR, ASCCd.UNRECOVERED_READ_ERROR, errmsg )
            }

        // ------------------------------------------------------------------------
        // Implementation of Format method
        override this.Format( initiatorTaskTag : ITT_T ) ( source : CommandSourceInfo ) : Task<unit> =
            let loginfo = struct( m_ObjID, ValueSome( source ), ValueSome( initiatorTaskTag ), ValueSome( m_LUN ) )
            if HLogger.IsVerbose then
                HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g ->
                    g.Gen1( loginfo, "VHDXFileMedia.Format." )
                )
            if this.IsOpened() then
                // Nothig to do
                Task.FromResult ()
            else
                let errmsg = sprintf "File is already closed. Filename=%s" m_Config.FileName
                HLogger.ACAException( loginfo, SenseKeyCd.MEDIUM_ERROR, ASCCd.WRITE_ERROR, errmsg )
                raise <| SCSIACAException ( source, true, SenseKeyCd.MEDIUM_ERROR, ASCCd.MEDIUM_NOT_PRESENT, errmsg )

        // ------------------------------------------------------------------------
        // Notify logical unit reset.
        override _.NotifyLUReset ( initiatorTaskTag : ITT_T voption ) ( source : CommandSourceInfo voption ) : unit =
            // to close all of file handle, redirect to Finalize method.
            if HLogger.IsVerbose then
                HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g ->
                    let loginfo = struct( m_ObjID, source, initiatorTaskTag, ValueSome( m_LUN ) )
                    g.Gen1( loginfo, "VHDXFileMedia.NotifyLUReset." )
                )
            ( this :> IMedia ).Closing()

        // ------------------------------------------------------------------------
        // Media control request.
        override _.MediaControl ( request : MediaCtrlReq.T_Request ) : Task<MediaCtrlRes.T_Response> =
            task {
                let loginfo = struct( m_ObjID, ValueNone, ValueNone, ValueSome m_LUN )
                if HLogger.IsVerbose then
                    HLogger.Trace( LogID.V_INTERFACE_CALLED, fun g -> g.Gen1( loginfo, "VHDXFileMedia.MediaControl." ) )

                return MediaCtrlRes.U_Unexpected( "Plain file media does not support media controls." )
            }

        // ------------------------------------------------------------------------
        // Get block count
        override _.BlockCount =
            Functions.CalcBlockCount64 m_VirtualDiskSize m_BlockSize

        // ------------------------------------------------------------------------
        // Get block size
        override _.BlockSize = m_BlockSize

        // ------------------------------------------------------------------------
        // Get write protect
        override _.WriteProtect = m_Config.WriteProtect

        // ------------------------------------------------------------------------
        // Media index ID
        override _.MediaIndex = m_Config.IdentNumber

        // ------------------------------------------------------------------------
        // String that descripts this media.
        override _.DescriptString =
            sprintf "VHDX File Media(File Name=%s)" m_Config.FileName

        // ------------------------------------------------------------------------
        // Obtain the total number of read bytes.
        override _.GetReadBytesCount() : ResCountResult[] =
            m_ReadBytesCounter.Get DateTime.UtcNow

        // ------------------------------------------------------------------------
        // Obtain the total number of written bytes.
        override _.GetWrittenBytesCount() : ResCountResult[] =
            m_WrittenBytesCounter.Get DateTime.UtcNow

        // ------------------------------------------------------------------------
        // Obtain the tick count of read operation.
        override _.GetReadTickCount() : ResCountResult[] =
            // Tick ​​counts are calculated in Stopwatch.Frequency units, so they are converted to milliseconds.
            m_ReadTickCounter.Get DateTime.UtcNow
            |> Array.map ( fun itr -> {
                itr with
                    Value = itr.Value / ( Stopwatch.Frequency / 1000L )
            })

        // ------------------------------------------------------------------------
        // Obtain the tick count of write operation.
        override _.GetWriteTickCount() : ResCountResult[] =
            // Tick ​​counts are calculated in Stopwatch.Frequency units, so they are converted to milliseconds.
            m_WriteTickCounter.Get DateTime.UtcNow
            |> Array.map ( fun itr -> {
                itr with
                    Value = itr.Value / ( Stopwatch.Frequency / 1000L )
            })

        // ------------------------------------------------------------------------
        // Get sub media object.
        override _.GetSubMedia() : IMedia list =
            // A VHDX file is a peripheral medium; no further child entities can exist beyond it.
            []

    //=========================================================================
    // Static method

    /// <summary>
    ///  Create instance of VHDXFileMedia class.
    /// </summary>
    /// <param name="statusMaster">
    ///  Interface of StatusMaster instance.
    /// </param>
    /// <param name="smObjID">
    ///  Object ID of the StatusMaster. This is used for log output.
    /// </param>
    /// <param name="config">
    ///  Configuration of this VHDX media
    /// </param>
    /// <param name="killer">
    ///  Killer object that notice terminate request to this object.
    /// </param>
    /// <param name="LUN">
    ///  LUN of LU which access to this media.
    /// </param>
    /// <param name="multiplicity">
    ///   Maximum number of simultaneous accesses.
    /// </param>
    static member CreateInstance
            ( statusMaster : IStatus )
            ( smObjID : OBJIDX_T )
            ( config : TargetGroupConf.T_VHDXFile )
            ( killer : IKiller )
            ( LUN : LUN_T )
            ( multiplicity : uint32 ) : Task<VhdxFileMedia> =
        task {
            let loginfo = struct( smObjID, ValueNone, ValueNone, ValueSome( LUN ) )
            HLogger.Trace( LogID.I_TRY_OPEN_FILE, fun g -> g.Gen1( loginfo, config.FileName ) )

            // Open specified file.
            let fa =
                try
                    FileAccessor( config.FileName, multiplicity, config.WriteProtect )
                with
                | _ as x ->
                    HLogger.Trace( LogID.E_FILE_OPEN_ERROR, fun g -> g.Gen3( loginfo, config.FileName, x.GetType() |> _.ToString(), x.Message ) )
                    reraise()

            try
                // Load all of VHDX files.
                let! all = VhdxReader.ReadAllStructures fa
                let lastidx = all.Length - 1
                let ffa, fvs = all.[ lastidx ]

                let lm = VhdxLogManager( LUN, ffa, fvs.ImmHeader, fvs.LoadedVarHeader )

                let! fvs2 =
                    // Flush any unresolved logs that existed at the time of loading.
                    if config.WriteProtect |> not then
                        lm.FlushUnresolvedLogs fvs
                    else
                        Task.FromResult fvs

                if config.WriteProtect |> not then
                    // Although this is earlier than the intended timing,
                    // if opend in read/write mode, data write GUID is updated at this point.
                    do! lm.UpdateDataWriteGuid()

                    // Clear sector bitmaps
                    if fvs.VDI.HasParent then
                        do! lm.ClearUnreferencedSB fvs2

                let allfa, allvs = all |> Array.unzip
                allvs.[lastidx] <- fvs2

                HLogger.Trace( LogID.I_FILE_OPENED, fun g -> g.Gen1( loginfo, config.FileName ) )
                let timer = HTimer<unit>( Constants.VHDX_LOG_FLUSH_CHECK_INTERVAL )
                return new VhdxFileMedia( statusMaster, config, killer, LUN, multiplicity, allfa, allvs, lm, timer, Constants.VHDX_LOG_FLUSH_IDLE_TIMEOUT )
            with
            | _ as x ->
                fa.Close()
                HLogger.Trace( LogID.E_FILE_OPEN_ERROR, fun g -> g.Gen3( loginfo, config.FileName, x.GetType() |> _.ToString(), x.Message ) )
                return reraise()
        }

    //=========================================================================
    // Public method

    /// <summary>
    ///  Determine whether a file is open.
    /// </summary>
    member _.IsOpened() : bool =
        ( Array.isEmpty m_FileAccessors || Array.isEmpty m_Structures ) |> not

    //=========================================================================
    // Private method

    /// <summary>
    ///  Check whether the area to be written to the data is within the media size limits.
    /// </summary>
    /// <param name="mediaSize">
    ///  Specify the media size in bytes.
    /// </param>
    /// <param name="blockSize">
    ///  Specify the block length in bytes.
    /// </param>
    /// <param name="lba">
    ///  LBA requested as the write start position.
    /// </param>
    /// <param name="offset">
    ///  The offset for the start position of data writing. Writing is performed to ( LBA * blockSize ) + offset.
    /// </param>
    /// <param name="len">
    ///  Specifies the number of bytes of data to be written.
    /// </param>
    /// <returns>
    ///  Returns true if the area to be updated is within the media length limit.
    /// </returns>
    static member private CheckWriteRange ( mediaSize : uint64 ) ( blockSize : uint64 ) ( lba : BLKCNT64_T ) ( offset : uint64 ) ( len : uint64 ) : bool =
        if blockSize = 0UL || uint64 lba > UInt64.MaxValue / blockSize then
            false
        else
            let posa = uint64 lba * blockSize
            if posa > UInt64.MaxValue - offset then
                false
            else
                let posb = posa + offset
                if posb > mediaSize || len > UInt64.MaxValue - posb then
                    false
                else
                    posb + len <= mediaSize

    /// <summary>
    ///  Write data to the media. It is assumed that all necessary areas have already been allocated.
    /// </summary>
    /// <param name="vhdxfs">
    ///  The FileAccessor object for the CHDX file.
    /// </param>
    /// <param name="structures">
    ///  The VHDX structures data/
    /// </param>
    /// <param name="pos">
    ///  Starting position for writing data. Specifies the byte location on the virtual disk image.
    /// </param>
    /// <param name="data">
    ///  Data to write.
    /// </param>
    static member private WriteData ( vhdxfs : FileAccessor ) ( structures : VhdxStructures ) ( pos : uint64 ) ( data : ArraySegment<byte> ) : Task =
        task {

            let blockSize = structures.VDI.LogicalSectorSize |> Blocksize.toUInt64
            let writeBytesLength_u64 = uint64 data.Count

            // Write only the requested bytes. No payload-block-sized buffer is needed.
            let ps = PseudoSeqCond<uint64>( 0UL, ( fun v -> v < writeBytesLength_u64 ) )
            for bytesWritten in ps do
                let currentByte = pos + bytesWritten
                let struct( currentLBA, offsetInSector ) = Math.DivRem( currentByte, blockSize )
                let struct( payloadIndex, sectorIndex ) = VhdxCommons.LBAtoPayloadBlockIndex ( blkcnt_me.ofUInt64 currentLBA ) structures
                let payload = structures.BAT.Payloads.[ int32 payloadIndex ]

                let offsetInPayload = ( uint64 sectorIndex * blockSize ) + offsetInSector
                let bytesToWrite = min ( uint64 structures.VDI.PayloadBlockSize - offsetInPayload ) ( writeBytesLength_u64 - bytesWritten )
                let fileOffset = payload.FileOffset + offsetInPayload
                let sourceOffset = data.Offset + int32 bytesWritten
                do! vhdxfs.Write fileOffset ( ArraySegment( data.Array, sourceOffset, int bytesToWrite ) )
                ps.Next( bytesWritten + bytesToWrite )
        }

    /// <summary>
    ///  Close all of VHDX files.
    /// </summary>
    member private _.CloseAllFiles() : Task =
        task {
            let loginfo = struct( m_ObjID, ValueNone, ValueNone, ValueSome( m_LUN ) )
            do! m_Lock.WLock()

            HLogger.Trace( LogID.I_TRY_CLOSE_FILE, fun g -> g.Gen1( loginfo, m_Config.FileName ) )
            try
                do! m_LogManager.Flush()

                for fs in m_FileAccessors do
                    fs.Close()
                m_FileAccessors <- [||]
                m_Structures <- [||]
                do! m_Lock.Release()
            with
            | _ as x ->
                do! m_Lock.Release()
                HLogger.Trace( LogID.E_UNEXPECTED_ERROR, fun g -> g.Gen2( loginfo, x.GetType().ToString(), x.Message ) )
                reraise()
        }

    /// <summary>
    ///  Check whether the necessary area for writing user data has been allocated.
    /// </summary>
    /// <param name="structures">
    ///  The VHDX structure data.
    /// </param>
    /// <param name="lba">
    ///  The starting position for writing data.
    /// </param>
    /// <param name="blkCnt">
    ///  Length of data to write.
    /// </param>
    /// <returns>
    ///  Returns true if no additional memory allocation is required.
    /// </returns>
    member private _.CheckAlreadyAllocated ( structures : VhdxStructures ) ( lba : BLKCNT64_T ) ( blkCnt : BLKCNT64_T ) : bool =
        
        let blockSize = Blocksize.toUInt32 structures.VDI.LogicalSectorSize
        let pbBlkCnt = structures.VDI.PayloadBlockSize / blockSize |> uint64 |> blkcnt_me.ofUInt64

        let rec loop ( wpos : BLKCNT64_T ) : bool =
            if wpos < lba + blkCnt then
                
                let struct( pbidx, secidb ) = VhdxCommons.LBAtoPayloadBlockIndex wpos structures
                let pb = structures.BAT.Payloads.[ int32 pbidx ]
                match pb.State with
                | PayloadNotPresent
                | PayloadUndefined
                | PayloadZero
                | PayloadUnapped ->
                    // Need to allocate
                    false
                | PayloadFullyPresent ->
                    // allocated
                    loop ( wpos + pbBlkCnt - ( secidb |> uint64 |> blkcnt_me.ofUInt64 ) )
                | PayloadPartiallyPresent ->
                    // must be check sector bitmap
                    let struct( sbIdx, bytePos, bitPos ) = VhdxCommons.LBAtoSectorBitmapIndex wpos structures
                    let sbEntry = structures.BAT.SectorBitmap.[ int32 sbIdx ]
                    let sb = sbEntry.Bitmap
                    let bitValue = ( sb.[ int32 bytePos ] >>> ( int32 bitPos ) ) &&& 1uy
                    if bitValue <> 0uy then
                        // it is already marked as in use
                        loop ( blkcnt_me.Incr wpos )
                    else
                        // must be update sector bitmap
                        false
            else
                // all range had been allocated
                true
        loop lba

    /// Flush the update log at regular intervals.
    member private _.OnTimer() : Task<unit> =
        let lasstAccessTick = Volatile.Read( &m_LastAccessTick )
        let current = Environment.TickCount64
        if current - lasstAccessTick > m_LogFlushIdleTimeout then
            m_LogManager.Flush()
        else
            Task.FromResult()
