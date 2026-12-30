//=============================================================================
// Haruka Software Storage.
// BlockDeviceLUTest.fs : Test cases for BlockDeviceLU class.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.BlockDeviceLU

//=============================================================================
// Import declaration

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open System.Collections.Concurrent
open System.Collections.Immutable

open Xunit

open Haruka.Constants
open Haruka.Commons
open Haruka.BlockDeviceLU
open Haruka.IODataTypes
open Haruka.Test

//=============================================================================
// Class implementation

type BlockDeviceLU_Test () =

    ///////////////////////////////////////////////////////////////////////////
    // Common definition

    do
        let lock = GlbFunc.LogParamUpdateLock()
        HLogger.SetLogParameters( 100u, 100u, 0u, LogLevel.LOGLEVEL_OFF, stderr )
        lock.ReleaseMutex() |> ignore

    member _.GetTestFileName( fn : string ) =
        sprintf "%s%c%s" ( Path.GetTempPath() ) Path.DirectorySeparatorChar fn

    member private this.createBlockDevice() =
        let media = new CMedia_Stub(
            p_GetBlockSize = ( fun () -> Blocksize.BS_512 ),
            p_GetBlockCount = ( fun () -> blkcnt_me.ofUInt64 512UL )
        )
        let sm = new CStatus_Stub(
            p_CreateMedia = ( fun _ _ _ _ -> media )
        )
        let info : TargetGroupConf.T_BlockDevice = {
            Peripheral = TargetGroupConf.T_MEDIA.U_PlainFile(
                {
                    IdentNumber = mediaidx_me.fromPrim 0u;
                    MediaName = "";
                    FileName = "";
                    BlockSize = Blocksize.BS_512;
                    WriteProtect = false;
                }
            );
            OptimalTransferLength = blkcnt_me.ofUInt32 Constants.LU_DEF_OPTIMAL_TRANSFER_LENGTH;
        }
        media, sm, new BlockDeviceLU( BlockDeviceType.BDT_Normal, sm, lun_me.zero, 4u, info, Path.GetTempPath(), new HKiller() )

    
    static member private cmdSource() =
        {
            I_TNexus = new ITNexus( "INIT", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
            CID = cid_me.fromPrim 0us;
            ConCounter = concnt_me.fromPrim 0;
            TSIH = tsih_me.fromPrim 0us;
            ProtocolService = new CProtocolService_Stub();
            SessionKiller = new HKiller()
        }

    static member private defaultSCSICommand ( attr : TaskATTRCd )  =
        {
            I = false;
            F = true;
            R = false;
            W = false;
            ATTR = attr;
            LUN = lun_me.zero
            InitiatorTaskTag = itt_me.fromPrim 0u;
            ExpectedDataTransferLength = 0u;
            CmdSN = cmdsn_me.zero;
            ExpStatSN = statsn_me.zero;
            ScsiCDB = Array.empty;
            DataSegment = PooledBuffer.Empty;
            BidirectionalExpectedReadDataLength = 0u;
            ByteCount = 0u;
        }

    static member private defaultDataOutPDU =
        {
            F = false;
            LUN = lun_me.zero;
            InitiatorTaskTag = itt_me.fromPrim 0u;
            TargetTransferTag = ttt_me.fromPrim 0u;
            ExpStatSN = statsn_me.zero;
            DataSN = datasn_me.zero;
            BufferOffset = 0u;
            DataSegment = PooledBuffer.Empty;
            ByteCount = 0u;
        }

    static member private defSCSIACAException
        ( naca : bool voption )
        ( stat : ScsiCmdStatCd )
        ( senseKey : SenseKeyCd )
        ( asc : ASCCd ) =
            new SCSIACAException(
                naca,
                BlockDeviceLU_Test.cmdSource(),
                stat,
                new SenseData( true, senseKey, asc, "" ),
                ""
            )

    ///////////////////////////////////////////////////////////////////////////
    // Test cases

    [<Fact>]
    member this.AbortTask_001() =
        let mutable cnt = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <-
            ( fun _ _ _ _ ->
                Assert.Fail __LINE__
                cnt <- cnt + 1
            )

        sm.p_NotifyLUReset <- ( fun _ _ -> () )
        media.p_Terminate <- ( fun () -> () )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        ( lu :> ILU ).AbortTask source ( itt_me.fromPrim 0u ) ( itt_me.fromPrim 0u )

        Assert.StrictEqual( 0, cnt )


    [<Fact>]
    member this.AbortTask_002() =
        let mutable cnt1 = 0
        let _, _, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let br = new Barrier( 2 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            br.SignalAndWait()
        )

        let cnt = Array.zeroCreate<int32> 10
        let tasks = [|
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt.[0] <- cnt.[0] + 1
                ),
                p_GetSource = ( fun () -> source )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun _ ->
                    Assert.Fail __LINE__
                ),
                p_GetSource = ( fun () -> source )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt.[2] <- cnt.[2] + 1
                ),
                p_GetSource = ( fun () -> source )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                p_NotifyTerminate = ( fun _ ->
                    Assert.Fail __LINE__
                ),
                p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK ),
                p_GetSource = ( fun () -> source )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt.[4] <- cnt.[4] + 1
                ),
                p_GetSource = ( fun () -> source )
            );
        |]
        let queue1 = {
            Queue =
                let w =
                    tasks
                    |> Seq.map ( fun itr -> BDTaskStat.TASK_STAT_Running( itr :> IBlockDeviceTask ) )
                w.ToImmutableArray()
            ACA = ValueNone
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).AbortTask source ( itt_me.fromPrim 0u ) ( itt_me.fromPrim 0u )

        Assert.True(( br.SignalAndWait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt.[0] )
        Assert.StrictEqual( 0, cnt.[1] )
        Assert.StrictEqual( 1, cnt.[2] )
        Assert.StrictEqual( 0, cnt.[3] )
        Assert.StrictEqual( 1, cnt.[4] )

        let queue2 = pc.GetField( "m_TaskSet" ) :?> TaskSet

        Assert.True(( ( BDTaskStat.getTask queue2.Queue.[0] ) = tasks.[1] ))
        Assert.True(( ( BDTaskStat.getTask queue2.Queue.[1] ) = tasks.[3] ))
        Assert.StrictEqual( 2, queue2.Queue.Length )

    [<Fact>]
    member this.AbortTask_004() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.Fail __LINE__
        )

        let task1 =
            BDTaskStat.TASK_STAT_Running (
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        if cnt1 = 1 then
                            raise <| Exception( "" )
                        if cnt1 = 2 then
                            sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () ->
                        BlockDeviceLU_Test.cmdSource()
                    )
                )
            )
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty.Add task1;
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
            sema2.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )

        ( lu :> ILU ).AbortTask source ( itt_me.fromPrim 0u ) ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 2, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

    [<Fact>]
    member this.AbortTask_005() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )

        let testTask =
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        if cnt1 = 1 then
                            Assert.False( flg )
                            raise <| Exception( "" )
                        else
                            Assert.True( flg )
                        if cnt1 = 2 then
                            sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () ->
                        {
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                            CID = cid_me.fromPrim 1us;
                            ConCounter = concnt_me.fromPrim 1;
                            TSIH = tsih_me.fromPrim 0us;
                            ProtocolService = new CProtocolService_Stub();
                            SessionKiller = new HKiller()
                        }
                    )
                )
            )
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty.Add testTask;
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
            sema2.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )

        ( lu :> ILU ).AbortTask source ( itt_me.fromPrim 0u ) ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 2, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

    [<Fact>]
    member this.AbortTask_006() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let _, _, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let testTask =
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt2 <- cnt2 + 1
                    if cnt2 = 16 then
                        sema2.Release() |> ignore
                )
            )
        let testTasks = [| 
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( testTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).AbortTask source ( itt_me.fromPrim 0u ) ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 16, cnt2 )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.AbortTask_007() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let testTasks1 = [|
            BDTaskStat.TASK_STAT_Dormant(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 5u ),
                    p_GetSource = ( fun () -> source ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK ),
                    p_Execute = ( fun () ->
                        fun () -> task {
                            cnt2 <- cnt2 + 1
                            sema2.Release() |> ignore
                        }, id
                    ),
                    p_GetCDB = ( fun () ->
                        let c : InquiryCDB = {
                            OperationCode = 0x12uy;
                            EVPD = false;
                            PageCode = 0uy;
                            AllocationLength = 0us;
                            Control = 0uy;
                        }
                        ValueSome( c )
                    )
                )
            )
        |]
        let queue1 = {
            Queue = testTasks1.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).AbortTask source ( itt_me.fromPrim 0u ) ( itt_me.fromPrim 99u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt2 )

    [<Fact>]
    member this.AbortTaskSet_001() =
        let mutable cnt = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun _ _ _ _ ->
            Assert.Fail __LINE__
            cnt <- cnt + 1
        )

        sm.p_NotifyLUReset <- ( fun _ _ -> () )
        media.p_Terminate <- ( fun () -> () )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        ( lu :> ILU ).AbortTaskSet source ( itt_me.fromPrim 0u )

        Assert.StrictEqual( 0, cnt )


    [<Fact>]
    member this.AbortTaskSet_002() =
        let mutable cnt1 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let cnt = Array.zeroCreate<int32> 10
        let tasks = [|
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun _ ->
                        Assert.Fail __LINE__
                    ),
                    p_GetSource = ( fun () -> 
                        {
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                            CID = cid_me.fromPrim 1us;
                            ConCounter = concnt_me.fromPrim 1;
                            TSIH = tsih_me.fromPrim 0us;
                            ProtocolService = new CProtocolService_Stub();
                            SessionKiller = new HKiller()
                        }
                    ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
                )
            );
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        Assert.False( flg )
                        cnt.[1] <- cnt.[1] + 1
                    ),
                    p_GetSource = ( fun () -> source )
                )
            );
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        Assert.Fail __LINE__
                    ),
                    p_GetSource = ( fun () -> source )
                )
            );
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        Assert.False( flg )
                        cnt.[3] <- cnt.[3] + 1
                    ),
                    p_GetSource = ( fun () -> source )
                )
            );
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        Assert.Fail __LINE__
                    ),
                    p_GetSource = ( fun () -> 
                        {
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                            CID = cid_me.fromPrim 1us;
                            ConCounter = concnt_me.fromPrim 1;
                            TSIH = tsih_me.fromPrim 0us;
                            ProtocolService = new CProtocolService_Stub();
                            SessionKiller = new HKiller()
                        }
                    )
                )
            );
        |]

        let queue1 = {
            Queue = tasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).AbortTaskSet source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 0, cnt.[0] )
        Assert.StrictEqual( 1, cnt.[1] )
        Assert.StrictEqual( 0, cnt.[2] )
        Assert.StrictEqual( 1, cnt.[3] )
        Assert.StrictEqual( 0, cnt.[4] )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.True(( ( BDTaskStat.getTask m_TaskSet.Queue.[0] ) = ( BDTaskStat.getTask tasks.[0] ) ))
        Assert.True(( ( BDTaskStat.getTask m_TaskSet.Queue.[1] ) = ( BDTaskStat.getTask tasks.[2] ) ))
        Assert.True(( ( BDTaskStat.getTask m_TaskSet.Queue.[2] ) = ( BDTaskStat.getTask tasks.[4] ) ))
        Assert.StrictEqual( 3, m_TaskSet.Queue.Length )

    [<Fact>]
    member this.AbortTaskSet_004() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.Fail __LINE__
        )

        let testTask =
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        if cnt1 = 1 then
                            raise <| Exception( "" )
                        if cnt1 = 2 then
                            sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () -> source )
                )
            )
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty.Add testTask;
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )
        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
            sema2.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )

        ( lu :> ILU ).AbortTaskSet source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 2, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )


    [<Fact>]
    member this.AbortTaskSet_005() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )
        let sema4 = new SemaphoreSlim( 0 )

        let testTasks = [|
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        Assert.False( flg )
                        if cnt1 = 1 then
                            raise <| Exception( "" )
                        if cnt1 = 2 then
                            sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () -> source )
                )
            );
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt2 <- cnt2 + 1
                        Assert.True( flg )
                        sema2.Release() |> ignore
                    ),
                    p_GetSource = ( fun () ->
                        {
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                            CID = cid_me.fromPrim 1us;
                            ConCounter = concnt_me.fromPrim 1;
                            TSIH = tsih_me.fromPrim 0us;
                            ProtocolService = new CProtocolService_Stub();
                            SessionKiller = new HKiller()
                        }
                    )
                )
            );
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
            sema4.Release() |> ignore
        )

        ( lu :> ILU ).AbortTaskSet source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 2, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

        Assert.True(( sema4.Wait 100000 ))
        Assert.StrictEqual( 1, cnt4 )

    [<Fact>]
    member this.AbortTaskSet_006() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let testTask =
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt2 <- cnt2 + 1
                    if cnt2 = 16 then
                        sema2.Release() |> ignore
                ),
                p_GetSource = ( fun () -> source )
            )
        let testTasks = [|
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( testTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).AbortTaskSet source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 16, cnt2 )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.AbortTaskSet_007() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let testTasks1 = [|
            BDTaskStat.TASK_STAT_Dormant(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_GetSource = ( fun () -> 
                        {
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                            CID = cid_me.fromPrim 1us;
                            ConCounter = concnt_me.fromPrim 1;
                            TSIH = tsih_me.fromPrim 0us;
                            ProtocolService = new CProtocolService_Stub();
                            SessionKiller = new HKiller()
                        }
                    ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK ),
                    p_Execute = ( fun () ->
                        fun () -> task {
                            cnt2 <- cnt2 + 1
                            sema2.Release() |> ignore
                        }, id
                    ),
                    p_GetCDB = ( fun () ->
                        let c : InquiryCDB = {
                            OperationCode = 0x12uy;
                            EVPD = false;
                            PageCode = 0uy;
                            AllocationLength = 0us;
                            Control = 0uy;
                        }
                        ValueSome( c )
                    )
                )
            )
        |]
        let queue1 = {
            Queue = testTasks1.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).AbortTaskSet source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt2 )

    [<Fact>]
    member this.ClearACA_001() =
        let mutable cnt = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun _ _ _ _ ->
            Assert.Fail __LINE__
            cnt <- cnt + 1
        )

        sm.p_NotifyLUReset <- ( fun _ _ -> () )
        media.p_Terminate <- ( fun () -> () )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        ( lu :> ILU ).ClearACA source ( itt_me.fromPrim 0u )

        Assert.StrictEqual( 0, cnt )

    [<Fact>]
    member this.ClearACA_002() =
        let mutable cnt1 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let cnt = Array.zeroCreate<int32> 10
        let testTasks1 = [|
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun _ ->
                    Assert.Fail __LINE__
                ),
                p_GetSource = ( fun () -> 
                    {
                        I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                        CID = cid_me.fromPrim 1us;
                        ConCounter = concnt_me.fromPrim 1;
                        TSIH = tsih_me.fromPrim 0us;
                        ProtocolService = new CProtocolService_Stub();
                        SessionKiller = new HKiller()
                    }
                ),
                p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt.[1] <- cnt.[1] + 1
                ),
                p_GetSource = ( fun () -> source ),
                p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.Fail __LINE__
                ),
                p_GetSource = ( fun () -> source )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun _ ->
                    Assert.Fail __LINE__
                ),
                p_GetSource = ( fun () -> source ),
                p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.HEAD_OF_QUEUE_TASK )
            );
        |]
        let testTasks2 = [|
            for itr in testTasks1 -> BDTaskStat.TASK_STAT_Running( itr )
        |]
        let queue1 = {
            Queue = testTasks2.ToImmutableArray();
            ACA = ValueSome( 
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).ClearACA source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 0, cnt.[0] )
        Assert.StrictEqual( 1, cnt.[1] )
        Assert.StrictEqual( 0, cnt.[2] )
        Assert.StrictEqual( 0, cnt.[3] )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.True(( ( BDTaskStat.getTask m_TaskSet.Queue.[0] ) = testTasks1.[0] ))
        Assert.True(( ( BDTaskStat.getTask m_TaskSet.Queue.[1] ) = testTasks1.[2] ))
        Assert.True(( ( BDTaskStat.getTask m_TaskSet.Queue.[2] ) = testTasks1.[3] ))
        Assert.StrictEqual( 3, m_TaskSet.Queue.Length )
        let waca = m_TaskSet.ACA
        Assert.True( waca.IsNone )


    [<Fact>]
    member this.ClearACA_004() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.Fail __LINE__
        )

        let testTask =
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        if cnt1 = 1 then
                            raise <| Exception( "" )
                        if cnt1 = 2 then
                            sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () -> source ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
                )
            )
        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add testTask;
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
            sema2.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )

        ( lu :> ILU ).ClearACA source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 2, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

    [<Fact>]
    member this.ClearACA_005() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )
        let sema4 = new SemaphoreSlim( 0 )

        let testTasks = [|
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        Assert.False( flg )
                        if cnt1 = 1 then
                            raise <| Exception( "" )
                        if cnt1 = 2 then
                            sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () -> source ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
                )
            );
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt2 <- cnt2 + 1
                        Assert.True( flg )
                        sema2.Release() |> ignore
                    ),
                    p_GetSource = ( fun () ->
                        {
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                            CID = cid_me.fromPrim 1us;
                            ConCounter = concnt_me.fromPrim 1;
                            TSIH = tsih_me.fromPrim 0us;
                            ProtocolService = new CProtocolService_Stub();
                            SessionKiller = new HKiller()
                        }
                    )
                )
            );
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
            sema4.Release() |> ignore
        )

        ( lu :> ILU ).ClearACA source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 2, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

        Assert.True(( sema4.Wait 100000 ))
        Assert.StrictEqual( 1, cnt4 )


    [<Fact>]
    member this.ClearACA_006() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let testTask =
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt2 <- cnt2 + 1
                    if cnt2 = 16 then
                        sema2.Release() |> ignore
                ),
                p_GetSource = ( fun () -> source ),
                p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
            )
        let testTasks = [|
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( testTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )
        
        ( lu :> ILU ).ClearACA source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 16, cnt2 )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.ClearACA_007() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let testTasks1 = [|
            BDTaskStat.TASK_STAT_Dormant(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_GetSource = ( fun () -> source ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK ),
                    p_Execute = ( fun () ->
                        fun () -> task {
                            cnt2 <- cnt2 + 1
                            sema2.Release() |> ignore
                        }, id
                    ),
                    p_GetCDB = ( fun () ->
                        let c : InquiryCDB = {
                            OperationCode = 0x12uy;
                            EVPD = false;
                            PageCode = 0uy;
                            AllocationLength = 0us;
                            Control = 0uy;
                        }
                        ValueSome( c )
                    )
                )
            )
        |]
        let queue1 = {
            Queue = testTasks1.ToImmutableArray();
            ACA = ValueSome( 
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).ClearACA source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt2 )

    [<Fact>]
    member this.ClearTaskSet_001() =
        let mutable cnt = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun _ _ _ _ ->
            Assert.Fail __LINE__
            cnt <- cnt + 1
        )

        sm.p_NotifyLUReset <- ( fun _ _ -> () )
        media.p_Terminate <- ( fun () -> () )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        ( lu :> ILU ).ClearTaskSet source ( itt_me.fromPrim 0u )

        Assert.StrictEqual( 0, cnt )

    [<Fact>]
    member this.ClearTaskSet_002() =
        let mutable cnt1 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let cnt = Array.zeroCreate<int32> 10
        let testTasks1 = [|
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.True( flg )
                    cnt.[0] <- cnt.[0] + 1
                ),
                p_GetSource = ( fun () -> 
                    {
                        I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                        CID = cid_me.fromPrim 1us;
                        ConCounter = concnt_me.fromPrim 1;
                        TSIH = tsih_me.fromPrim 0us;
                        ProtocolService = new CProtocolService_Stub();
                        SessionKiller = new HKiller()
                    }
                )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt.[1] <- cnt.[1] + 1
                ),
                p_GetSource = ( fun () -> source )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt.[2] <- cnt.[2] + 1
                ),
                p_GetSource = ( fun () -> source )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.True( flg )
                    cnt.[3] <- cnt.[3] + 1
                ),
                p_GetSource = ( fun () -> 
                    {
                        I_TNexus = new ITNexus( "INIT_3", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                        CID = cid_me.fromPrim 1us;
                        ConCounter = concnt_me.fromPrim 1;
                        TSIH = tsih_me.fromPrim 0us;
                        ProtocolService = new CProtocolService_Stub();
                        SessionKiller = new HKiller()
                    }
                )
            );
        |]
        let testTasks2 = [|
            BDTaskStat.TASK_STAT_Running( testTasks1.[0] )
            BDTaskStat.TASK_STAT_Dormant( testTasks1.[1] )
            BDTaskStat.TASK_STAT_Running( testTasks1.[2] )
            BDTaskStat.TASK_STAT_Dormant( testTasks1.[3] )
        |]
        let queue1 = {
            Queue = testTasks2.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).ClearTaskSet source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt.[0] )
        Assert.StrictEqual( 1, cnt.[1] )
        Assert.StrictEqual( 1, cnt.[2] )
        Assert.StrictEqual( 1, cnt.[3] )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.ClearTaskSet_004() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.Fail __LINE__
        )

        let testTask =
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        if cnt1 = 1 then
                            raise <| Exception( "" )
                        if cnt1 = 2 then
                            sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () -> source )
                )
            )
        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add testTask;
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
            sema2.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )

        ( lu :> ILU ).ClearTaskSet source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 2, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

    [<Fact>]
    member this.ClearTaskSet_005() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )
        let sema4 = new SemaphoreSlim( 0 )

        let testTask = [|
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        Assert.False( flg )
                        if cnt1 = 1 then
                            raise <| Exception( "" )
                        if cnt1 = 2 then
                            sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () -> source )
                )
            );
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt2 <- cnt2 + 1
                        Assert.True( flg )
                        sema2.Release() |> ignore
                    ),
                    p_GetSource = ( fun () ->
                        {
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                            CID = cid_me.fromPrim 1us;
                            ConCounter = concnt_me.fromPrim 1;
                            TSIH = tsih_me.fromPrim 0us;
                            ProtocolService = new CProtocolService_Stub();
                            SessionKiller = new HKiller()
                        }
                    )
                )
            );
        |]
        let queue1 = {
            Queue = testTask.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
            sema4.Release() |> ignore
        )

        ( lu :> ILU ).ClearTaskSet source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 2, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

        Assert.True(( sema4.Wait 100000 ))
        Assert.StrictEqual( 1, cnt4 )

    [<Fact>]
    member this.ClearTaskSet_006() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let testTask =
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt2 <- cnt2 + 1
                    if cnt2 = 16 then
                        sema2.Release() |> ignore
                ),
                p_GetSource = ( fun () -> source )
            )
        let testTasks = [|
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( testTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).ClearTaskSet source ( itt_me.fromPrim 0u )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 16, cnt2 )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.LogicalUnitReset_001() =
        let mutable cnt = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun _ _ _ _ ->
            Assert.Fail __LINE__
            cnt <- cnt + 1
        )

        sm.p_NotifyLUReset <- ( fun _ _ -> () )
        media.p_Terminate <- ( fun () -> () )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        ( lu :> ILU ).LogicalUnitReset ( ValueSome source ) ( ValueSome( itt_me.fromPrim 0u ) ) true

        Assert.StrictEqual( 0, cnt )


    [<Fact>]
    member this.LogicalUnitReset_002() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let cnt = Array.zeroCreate<int32> 10
        let testTasks1 = [|
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.True( flg )
                    cnt.[0] <- cnt.[0] + 1
                ),
                p_GetSource = ( fun () -> 
                    {
                        I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                        CID = cid_me.fromPrim 1us;
                        ConCounter = concnt_me.fromPrim 1;
                        TSIH = tsih_me.fromPrim 0us;
                        ProtocolService = new CProtocolService_Stub();
                        SessionKiller = new HKiller()
                    }
                )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt.[1] <- cnt.[1] + 1
                ),
                p_GetSource = ( fun () -> source )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt.[2] <- cnt.[2] + 1
                ),
                p_GetSource = ( fun () -> source )
            );
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.True( flg )      // True if LU Reset is requested by another session
                    cnt.[3] <- cnt.[3] + 1
                ),
                p_GetSource = ( fun () -> 
                    {
                        I_TNexus = new ITNexus( "INIT_3", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                        CID = cid_me.fromPrim 1us;
                        ConCounter = concnt_me.fromPrim 1;
                        TSIH = tsih_me.fromPrim 0us;
                        ProtocolService = new CProtocolService_Stub();
                        SessionKiller = new HKiller()
                    }
                )
            );
        |]
        let testTasks1 = [|
            BDTaskStat.TASK_STAT_Running( testTasks1.[0] )
            BDTaskStat.TASK_STAT_Dormant( testTasks1.[1] )
            BDTaskStat.TASK_STAT_Running( testTasks1.[2] )
            BDTaskStat.TASK_STAT_Dormant( testTasks1.[3] )
        |]
        let queue1 = {
            Queue = testTasks1.ToImmutableArray();
            ACA = ValueSome( 
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        sm.p_NotifyLUReset <- ( fun lun arglu ->
            Assert.StrictEqual( lun_me.zero, lun )
            Assert.True(( arglu = ( lu :> ILU ) ))
            cnt2 <- cnt2 + 1
            sema2.Release() |> ignore
        )
        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )

        ( lu :> ILU ).LogicalUnitReset ( ValueSome source ) ( ValueSome ( itt_me.fromPrim 0u ) ) true

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

        Assert.StrictEqual( 1, cnt.[0] )
        Assert.StrictEqual( 1, cnt.[1] )
        Assert.StrictEqual( 1, cnt.[2] )
        Assert.StrictEqual( 1, cnt.[3] )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue
        let waca = m_TaskSet.ACA
        Assert.True( waca.IsNone )

    [<Fact>]
    member this.LogicalUnitReset_004() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.Fail __LINE__
        )

        let testTask =
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        sema1.Release() |> ignore
                        raise <| Exception( "" )
                    ),
                    p_GetSource = ( fun () -> source )
                )
            )
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty.Add testTask;
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
            sema2.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )

        ( lu :> ILU ).LogicalUnitReset ( ValueSome source ) ( ValueSome ( itt_me.fromPrim 0u ) ) true

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

    [<Fact>]
    member this.LogicalUnitReset_005() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )
        let sema4 = new SemaphoreSlim( 0 )

        let testTasks = [|
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        Assert.False( flg )
                        sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () -> source ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
                )
            );
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt2 <- cnt2 + 1
                        Assert.True( flg )      // True if LU Reset is requested by another session
                        sema2.Release() |> ignore
                        raise <| Exception( "" )
                    ),
                    p_GetSource = ( fun () ->
                        {
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                            CID = cid_me.fromPrim 1us;
                            ConCounter = concnt_me.fromPrim 1;
                            TSIH = tsih_me.fromPrim 0us;
                            ProtocolService = new CProtocolService_Stub();
                            SessionKiller = new HKiller()
                        }
                    )
                )
            );
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
            sema4.Release() |> ignore
        )

        ( lu :> ILU ).LogicalUnitReset ( ValueSome source ) ( ValueSome ( itt_me.fromPrim 0u ) ) true

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

        Assert.True(( sema4.Wait 100000 ))
        Assert.StrictEqual( 1, cnt4 )

    [<Fact>]
    member this.LogicalUnitReset_006() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )
        let sema4 = new SemaphoreSlim( 0 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun source cnd pdu lun ->
            Assert.StrictEqual( OpcodeCd.SCSI_TASK_MGR_RES, pdu.Opcode )
            let tmpdu = pdu :?> TaskManagementFunctionResponsePDU
            Assert.StrictEqual( cid_me.fromPrim 0us, source )
            Assert.StrictEqual( concnt_me.fromPrim 0, cnd )
            Assert.StrictEqual( TaskMgrResCd.FUNCTION_COMPLETE, tmpdu.Response )
            Assert.StrictEqual( itt_me.fromPrim 0u, tmpdu.InitiatorTaskTag )
            Assert.StrictEqual( lun_me.zero, lun )
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )

        let testTask =
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt2 <- cnt2 + 1
                    if cnt2 = 16 then
                        sema2.Release() |> ignore
                ),
                p_GetSource = ( fun () -> source )
            )
        let testTasks = [|
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( testTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
            sema4.Release() |> ignore
        )

        ( lu :> ILU ).LogicalUnitReset ( ValueSome source ) ( ValueSome ( itt_me.fromPrim 0u ) ) true

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 16, cnt2 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

        Assert.True(( sema4.Wait 100000 ))
        Assert.StrictEqual( 1, cnt4 )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.LogicalUnitReset_007() =
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let sema3 = new SemaphoreSlim( 0 )
        let sema4 = new SemaphoreSlim( 0 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
            sema4.Release() |> ignore
        )

        ( lu :> ILU ).LogicalUnitReset ( ValueSome source ) ( ValueSome ( itt_me.fromPrim 0u ) ) false

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

        Assert.True(( sema4.Wait 100000 ))
        Assert.StrictEqual( 1, cnt4 )

    [<Fact>]
    member this.LogicalUnitReset_008() =
        let mutable cnt1 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let sema1 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )
        let sema4 = new SemaphoreSlim( 0 )

        let testTasks = [|
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_NotifyTerminate = ( fun flg ->
                        cnt1 <- cnt1 + 1
                        Assert.True( flg )  // Always true for LU Reset based on internal request
                        sema1.Release() |> ignore
                    ),
                    p_GetSource = ( fun () -> source ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
                )
            );
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
            sema3.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
            sema4.Release() |> ignore
        )

        // LU Reset based on internal request
        ( lu :> ILU ).LogicalUnitReset ValueNone ValueNone true

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema3.Wait 100000 ))
        Assert.StrictEqual( 1, cnt3 )

        Assert.True(( sema4.Wait 100000 ))
        Assert.StrictEqual( 1, cnt4 )

    [<Fact>]
    member this.NotifyLUReset_001() =
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        let testTask =
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt2 <- cnt2 + 1
                ),
                p_GetSource = ( fun () -> source )
            )
        let testTasks = [|
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( testTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
        )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        Assert.StrictEqual( 16, cnt2 )
        Assert.StrictEqual( 1, cnt3 )
        Assert.StrictEqual( 1, cnt4 )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.NotifyLUReset_002() =
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        let testTask =
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.True( flg )
                    cnt2 <- cnt2 + 1
                ),
                p_GetSource = ( fun () ->
                    {
                        I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                        CID = cid_me.fromPrim 1us;
                        ConCounter = concnt_me.fromPrim 1;
                        TSIH = tsih_me.fromPrim 0us;
                        ProtocolService = new CProtocolService_Stub();
                        SessionKiller = new HKiller()
                    }
                )
            )
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty.Add( BDTaskStat.TASK_STAT_Running( testTask ) );
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
        )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        Assert.StrictEqual( 1, cnt2 )
        Assert.StrictEqual( 1, cnt3 )
        Assert.StrictEqual( 1, cnt4 )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.NotifyLUReset_003() =
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
        )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

        Assert.StrictEqual( 1, cnt3 )
        Assert.StrictEqual( 1, cnt4 )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        Assert.StrictEqual( 1, cnt3 )
        Assert.StrictEqual( 1, cnt4 )

    [<Fact>]
    member this.NotifyLUReset_004() =
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        let testTask =
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_NotifyTerminate = ( fun flg ->
                    Assert.False( flg )
                    cnt2 <- cnt2 + 1
                    raise <| Exception( "" )
                ),
                p_GetSource = ( fun () -> source )
            )
        let testTasks = [|
            for i = 0 to 15 do
                BDTaskStat.TASK_STAT_Running( testTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt3 <- cnt3 + 1
            raise <| Exception( "" )
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt4 <- cnt4 + 1
        )

        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit

        Assert.StrictEqual( 16, cnt2 )
        Assert.StrictEqual( 1, cnt3 )
        Assert.StrictEqual( 1, cnt4 )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.DeleteTask_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        let testTasks1 = [|
            for i = 0 to 15 do
                yield new CBlockDeviceTask_Stub(
                    dummy = box i,
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim ( uint32 i ) ),
                    p_GetSource = ( fun () -> source )
                );
        |]
        let testTasks2 = [|
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( testTasks1.[i] )
        |]

        for j = 0 to 15 do
            let queue1 = {
                Queue = testTasks2.ToImmutableArray();
                ACA = ValueNone;
            }

            let queue2 =
                pc.Invoke( "DeleteTask", testTasks1.[j], queue1 ) :?> TaskSet

            Assert.StrictEqual( 15, queue2.Queue.Length )
            for i = 0 to 14 do
                if i < j then
                    let witt = ( BDTaskStat.getTask  queue2.Queue.[i] ).InitiatorTaskTag
                    Assert.StrictEqual( itt_me.fromPrim ( uint32 i ), witt )
                if i >= j then
                    let witt = ( BDTaskStat.getTask queue2.Queue.[i] ).InitiatorTaskTag
                    Assert.StrictEqual( itt_me.fromPrim ( uint32 i + 1u ), witt )

    [<Fact>]
    member this.DeleteTask_002() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        let testTasks1 = [|
            for i = 0 to 15 do
                yield new CBlockDeviceTask_Stub();
        |]
        let testTasks2 = [|
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( testTasks1.[i] )
        |]
        let queue1 = {
            Queue = testTasks2.ToImmutableArray();
            ACA = ValueNone;
        }

        let wtask =
            new CBlockDeviceTask_Stub(
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_GetSource = ( fun () -> source )
            );

        let queue2 =
            pc.Invoke( "DeleteTask", wtask, queue1 ) :?> TaskSet

        Assert.StrictEqual( 16, queue2.Queue.Length )
        for i = 0 to 15 do
            Assert.True(( ( BDTaskStat.getTask queue2.Queue.[i] ) = testTasks1.[i] ))

    [<Fact>]
    member this.DeleteTask_003() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueNone;
        }
        let wtask =
            new CBlockDeviceTask_Stub(
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                p_GetSource = ( fun () -> source )
            );
        let queue2 =
            pc.Invoke( "DeleteTask", wtask, queue1 ) :?> TaskSet

        Assert.Empty queue2.Queue

    [<Fact>]
    member this.CheckUnitAttentionStatus_001() =
        let media, sm, lu = this.createBlockDevice()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >

        let wtask = 
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () ->
                    {    // CDBTypes.Inquiry
                        OperationCode = 0x12uy;
                        EVPD = false;
                        PageCode = 0uy;
                        AllocationLength = 0us;
                        Control = 0uy;
                    } :> ICDB |> ValueSome
                ),
                p_GetSource = ( fun () -> BlockDeviceLU_Test.cmdSource() ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u )
            );

        ua.Clear()
        let r = pc.Invoke( "CheckUnitAttentionStatus", wtask ) :?> SCSIACAException voption
        Assert.True( r.IsNone )

    [<Fact>]
    member this.CheckUnitAttentionStatus_002() =
        let media, sm, lu = this.createBlockDevice()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >

        let wtask = 
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () ->
                    {    // CDBTypes.ReportLUNs
                        OperationCode = 0xA0uy;
                        SelectReport = 0uy;
                        AllocationLength = 0u;
                        Control = 0uy;
                    } :> ICDB |> ValueSome
                ),
                p_GetSource = ( fun () -> BlockDeviceLU_Test.cmdSource() ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u )
            );

        ua.Clear()
        let r = pc.Invoke( "CheckUnitAttentionStatus", wtask ) :?> SCSIACAException voption
        Assert.True( r.IsNone )

    [<Fact>]
    member this.CheckUnitAttentionStatus_003() =
        let media, sm, lu = this.createBlockDevice()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >

        let wtask = 
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () ->
                    {    // CDBTypes.RequestSense
                        OperationCode = 0x03uy;
                        DESC = false;
                        AllocationLength = 0uy;
                        Control = 0uy;
                    } :> ICDB |> ValueSome
                ),
                p_GetSource = ( fun () -> BlockDeviceLU_Test.cmdSource() ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u )
            );

        ua.Clear()
        let r = pc.Invoke( "CheckUnitAttentionStatus", wtask ) :?> SCSIACAException voption
        Assert.True( r.IsNone )

    [<Fact>]
    member this.CheckUnitAttentionStatus_004() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >

        let wtask = 
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () ->
                    { // TestUnitReadyCDB
                        OperationCode = 0uy;
                        Control = 0uy;
                    } :> ICDB |> ValueSome
                ),
                p_GetSource = ( fun () ->
                    {
                        source with
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                    }
                ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u )
            );

        ua.Clear()
        let r = pc.Invoke( "CheckUnitAttentionStatus", wtask ) :?> SCSIACAException voption
        Assert.True( r.IsNone )

    [<Fact>]
    member this.CheckUnitAttentionStatus_005() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >

        let wtask = 
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () ->
                    { // TestUnitReadyCDB
                        OperationCode = 0uy;
                        Control = 0uy;
                    } :> ICDB |> ValueSome
                ),
                p_GetSource = ( fun () ->
                    {
                        source with
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                    }
                ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u )
            );

        ua.Clear()
        ua.TryAdd(
            source.I_TNexus.InitiatorPortName,
            new SCSIACAException(
                ValueNone,
                source,
                ScsiCmdStatCd.CHECK_CONDITION,
                new SenseData(
                    true,
                    SenseKeyCd.ILLEGAL_REQUEST,
                    ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT,
                    ""
                ),
                ""
            )
        )
        |> ignore
        let r = pc.Invoke( "CheckUnitAttentionStatus", wtask ) :?> SCSIACAException voption
        Assert.True( r.IsNone )

    [<Fact>]
    member this.CheckUnitAttentionStatus_006() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >

        let wtask = 
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () ->
                    { // TestUnitReadyCDB
                        OperationCode = 0uy;
                        Control = 0uy;
                    } :> ICDB |> ValueSome
                ),
                p_GetSource = ( fun () -> source ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u )
            );

        ua.Clear()
        ua.TryAdd(
            ( new ITNexus( "INIT", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ).InitiatorPortName,
            new SCSIACAException(
                ValueNone,
                source,
                ScsiCmdStatCd.CHECK_CONDITION,
                new SenseData(
                    true,
                    SenseKeyCd.ILLEGAL_REQUEST,
                    ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT,
                    ""
                ),
                ""
            )
        )
        |> ignore
        let r = pc.Invoke( "CheckUnitAttentionStatus", wtask ) :?> SCSIACAException voption
        Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, r.Value.Status )

    [<Fact>]
    member this.CheckUnitAttentionStatus_007() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >

        let wtask = 
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () ->
                    { // TestUnitReadyCDB
                        OperationCode = 0uy;
                        Control = 0uy;
                    } :> ICDB |> ValueSome
                ),
                p_GetSource = ( fun () -> {
                        source with
                            I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                    }
                ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u )
            );

        ua.Clear()
        ua.TryAdd(
            source.I_TNexus.InitiatorPortName,
            BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
        )
        |> ignore
        ua.TryAdd(
            ( new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ).InitiatorPortName,
            new SCSIACAException(
                ValueNone,
                {
                    source with
                        I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                },
                ScsiCmdStatCd.TASK_ABORTED,
                new SenseData(
                    true,
                    SenseKeyCd.ILLEGAL_REQUEST,
                    ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT,
                    ""
                ),
                ""
            )
        )
        |> ignore
        let r = pc.Invoke( "CheckUnitAttentionStatus", wtask ) :?> SCSIACAException voption
        Assert.StrictEqual( ScsiCmdStatCd.TASK_ABORTED, r.Value.Status )

    [<Fact>]
    member this.LUResetStatus_001() =
        let mutable cnt = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        sm.p_NotifyLUReset <- ( fun _ _ -> () )
        media.p_Terminate <- ( fun () -> () )

        Assert.False(( ( lu :> ILU ).LUResetStatus ))
        pc.Invoke( "NotifyLUReset", source, itt_me.fromPrim 0u ) :?> unit
        Assert.True(( ( lu :> ILU ).LUResetStatus ))

    [<Fact>]
    member this.GetUnitAttention_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >

        ua.Clear()
        ua.TryAdd(
            source.I_TNexus.InitiatorPortName,
            BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
        )
        |> ignore
        ua.TryAdd(
            ( new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ).InitiatorPortName,
            new SCSIACAException(
                ValueNone,
                {
                    source with
                        I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                },
                ScsiCmdStatCd.TASK_ABORTED,
                new SenseData(
                    true,
                    SenseKeyCd.ILLEGAL_REQUEST,
                    ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT,
                    ""
                ),
                ""
            )
        )
        |> ignore

        let inlu = lu :> IInternalLU
        let r1 =
            inlu.GetUnitAttention( ( new ITNexus( "INIT", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ) )
        Assert.True( r1.IsSome )
        Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, r1.Value.Status )

        let r2 =
            inlu.GetUnitAttention( ( new ITNexus( "INIT", isid_me.fromElem 1uy 1uy 2us 3uy 4us, "TARG", tpgt_me.fromPrim 5us ) ) )
        Assert.True( r2.IsNone )

    [<Fact>]
    member this.GetUnitAttention_002() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >

        ua.Clear()
        let inlu = lu :> IInternalLU
        let r =
            inlu.GetUnitAttention( ( new ITNexus( "INIT", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ) )
        Assert.True( r.IsNone )

    [<Fact>]
    member this.ClearUnitAttention_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >
        let inlu = lu :> IInternalLU

        ua.Clear()

        inlu.ClearUnitAttention( ( new ITNexus( "INIT", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ) )
        Assert.StrictEqual( 0, ua.Count )

        ua.TryAdd(
            source.I_TNexus.InitiatorPortName,
            BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
        )
        |> ignore
        ua.TryAdd(
            ( new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ).InitiatorPortName,
            new SCSIACAException(
                ValueNone,
                {
                    source with
                        I_TNexus = new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us );
                },
                ScsiCmdStatCd.TASK_ABORTED,
                new SenseData(
                    true,
                    SenseKeyCd.ILLEGAL_REQUEST,
                    ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT,
                    ""
                ),
                ""
            )
        )
        |> ignore

        Assert.StrictEqual( 2, ua.Count )
        inlu.ClearUnitAttention( ( new ITNexus( "INIT", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ) )
        Assert.StrictEqual( 1, ua.Count )

        inlu.ClearUnitAttention( ( new ITNexus( "INIT", isid_me.zero, "TARG_ABC", tpgt_me.fromPrim 0us ) ) )
        Assert.StrictEqual( 1, ua.Count )


    [<Fact>]
    member this.EstablishUnitAttention_001() =
        let media, sm, lu = this.createBlockDevice()
        let pc = new PrivateCaller( lu )
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >
        let inlu = lu :> IInternalLU

        ua.Clear()

        let iportn_1 = ( new ITNexus( "INIT_1", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ).InitiatorPortName
        let iportn_2 = ( new ITNexus( "INIT_2", isid_me.zero, "TARG", tpgt_me.fromPrim 0us ) ).InitiatorPortName
        let ex_1 = BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
        let ex_2 = BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
        inlu.EstablishUnitAttention iportn_1 ex_1
        Assert.StrictEqual( 1, ua.Count )

        inlu.EstablishUnitAttention iportn_2 ex_2
        Assert.StrictEqual( 2, ua.Count )

        inlu.EstablishUnitAttention iportn_1 ex_1
        Assert.StrictEqual( 2, ua.Count )

    [<Fact>]
    member this.NotifyTerminateTask_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let cdb = { OperationCode = 0uy; Control = 0x00uy }
        let w = new SemaphoreSlim( 0 )
        let mutable cnt = 0
        let inlu = lu :> IInternalLU

        let taskStub_1 = new CBlockDeviceTask_Stub()
        taskStub_1.p_GetSource <- ( fun () -> source )
        taskStub_1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        taskStub_1.p_ReleasePooledBuffer <- id

        let taskStub_2 = new CBlockDeviceTask_Stub()
        taskStub_2.p_GetSource <- ( fun () -> source )
        taskStub_2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        taskStub_2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        taskStub_2.p_GetCDB <- ( fun () -> ValueSome cdb )
        taskStub_2.p_Execute <- ( fun () ->
            fun () -> task {
                cnt <- cnt + 1
                w.Release() |> ignore
            }, id
        )
        taskStub_2.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
        taskStub_2.p_ReleasePooledBuffer <- id

        let testTask = [|
            yield BDTaskStat.TASK_STAT_Dormant( taskStub_1 :> IBlockDeviceTask );
            yield BDTaskStat.TASK_STAT_Dormant( taskStub_2 :> IBlockDeviceTask );
        |]
        let queue1 = {
            Queue = testTask.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        inlu.NotifyTerminateTask taskStub_1

        w.Wait()
        Assert.StrictEqual( 1, cnt )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.StrictEqual( 1, m_TaskSet.Queue.Length )

    [<Fact>]
    member this.NotifyTerminateTaskWithException_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let inlu = lu :> IInternalLU
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )

        sm.p_NotifyLUReset <- ( fun _ _ ->
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )
        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
            sema2.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )

        let testTasks =[|
            for i = 0 to 15 do
                let dt = new CBlockDeviceTask_Stub()
                dt.p_GetSource <- ( fun () -> source )
                dt.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
                yield BDTaskStat.TASK_STAT_Dormant( dt :> IBlockDeviceTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        inlu.NotifyTerminateTaskWithException ( BDTaskStat.getTask testTasks.[0] ) ( new Exception() )

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.NotifyTerminateTaskWithException_002() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let inlu = lu :> IInternalLU
        let cdb = { OperationCode = 0uy; Control = 0x00uy }
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let w = new SemaphoreSlim(1)

        let testTasks = [|
            for i = 0 to 15 do
                let dt = new CBlockDeviceTask_Stub()
                dt.p_GetSource <- ( fun () -> source )
                dt.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
                dt.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
                dt.p_GetCDB <- ( fun () -> ValueSome cdb )
                dt.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
                dt.p_GetReceivedDataLength <- ( fun () -> 0u )
                dt.p_Execute <- ( fun () ->
                    cnt1 <- cnt1 + 1
                    ( fun () -> Task.FromResult() ), id
                )
                dt.p_ReleasePooledBuffer <- id
                yield BDTaskStat.TASK_STAT_Dormant( dt :> IBlockDeviceTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ _ _ _ _ _ _ ->
            cnt2 <- cnt2 + 1
            w.Release() |> ignore
        )

        w.Wait()

        let ex = new SCSIACAException ( source, true, SenseKeyCd.ABORTED_COMMAND, ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT, "" )
        inlu.NotifyTerminateTaskWithException ( BDTaskStat.getTask testTasks.[0] ) ex

        w.Wait()

        Assert.StrictEqual( 15, cnt1 )
        Assert.StrictEqual( 1, cnt2 )

    [<Fact>]
    member this.NotifyTerminateTaskWithException_003() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let inlu = lu :> IInternalLU
        let cdb = { OperationCode = 0uy; Control = 0x00uy }
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let sema1 = new SemaphoreSlim( 0 )
        let sema2 = new SemaphoreSlim( 0 )

        let testTasks = [|
            let dt1 = new CBlockDeviceTask_Stub()
            dt1.p_GetSource <- ( fun () -> source )
            dt1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
            dt1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
            dt1.p_GetCDB <- ( fun () -> ValueSome cdb )
            dt1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
            yield BDTaskStat.TASK_STAT_Running( dt1 :> IBlockDeviceTask )

            let dt2 = new CBlockDeviceTask_Stub()
            dt2.p_GetSource <- ( fun () -> source )
            dt2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
            dt2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
            dt2.p_GetCDB <- ( fun () -> ValueSome cdb )
            dt2.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
            dt2.p_Execute <- ( fun () ->
                raise <| SCSIACAException ( source, true, SenseKeyCd.ABORTED_COMMAND, ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT, "" )
                ( fun () -> Task.FromResult() ), id
            )
            yield BDTaskStat.TASK_STAT_Dormant( dt2 :> IBlockDeviceTask )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        sm.p_NotifyLUReset <- ( fun _ _ ->
            cnt1 <- cnt1 + 1
            sema1.Release() |> ignore
        )
        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
            sema2.Release() |> ignore
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ _ _ _ _ _ _ -> () )

        let ex = new SCSIACAException ( source, true, SenseKeyCd.ABORTED_COMMAND, ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT, "" )
        inlu.NotifyTerminateTaskWithException ( BDTaskStat.getTask testTasks.[0] ) ex

        Assert.True(( sema1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )

        Assert.True(( sema2.Wait 100000 ))
        Assert.StrictEqual( 1, cnt2 )

    [<Fact>]
    member _.FindQueueByITT_001() =
        let itn1 = ITNexus( "INIT1", isid_me.zero, "TARG1", tpgt_me.fromPrim 0us );
        let itn2 = ITNexus( "INIT2", isid_me.zero, "TARG2", tpgt_me.fromPrim 0us );
        let src1 = { BlockDeviceLU_Test.cmdSource() with I_TNexus = itn1 }
        let src2 = { BlockDeviceLU_Test.cmdSource() with I_TNexus = itn2 }
        let testTasks =
            [|
                BDTaskStat.TASK_STAT_Running(
                    new CBlockDeviceTask_Stub(
                        p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                        p_GetSource = ( fun () -> src1 )
                    ) :> IBlockDeviceTask
                );
                BDTaskStat.TASK_STAT_Running(
                    new CBlockDeviceTask_Stub(
                        p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                        p_GetSource = ( fun () -> src1 )
                    ) :> IBlockDeviceTask
                );
                BDTaskStat.TASK_STAT_Running(
                    new CBlockDeviceTask_Stub(
                        p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 2u ),
                        p_GetSource = ( fun () -> src1 )
                    ) :> IBlockDeviceTask
                );
                BDTaskStat.TASK_STAT_Running(
                    new CBlockDeviceTask_Stub(
                        p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 3u ),
                        p_GetSource = ( fun () -> src1 )
                    ) :> IBlockDeviceTask
                );
                BDTaskStat.TASK_STAT_Running(
                    new CBlockDeviceTask_Stub(
                        p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 4u ),
                        p_GetSource = ( fun () -> src1 )
                    ) :> IBlockDeviceTask
                );
                BDTaskStat.TASK_STAT_Running(
                    new CBlockDeviceTask_Stub(
                        p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 5u ),
                        p_GetSource = ( fun () -> src2 )
                    ) :> IBlockDeviceTask
                );
            |]
        let immTestTasks = testTasks.ToImmutableArray()

        let r1 =
            PrivateCaller.Invoke< BlockDeviceLU >( "FindQueueByITT", [| immTestTasks :> obj; src1 :> obj; ( itt_me.fromPrim 0u ) :> obj; |] ) :?> int
        Assert.StrictEqual( 0, r1 )

        let r2 =
            PrivateCaller.Invoke< BlockDeviceLU >( "FindQueueByITT", [| immTestTasks :> obj; src1 :> obj; ( itt_me.fromPrim 4u ) :> obj; |] ) :?> int
        Assert.StrictEqual( 4, r2 )

        let r3 =
            PrivateCaller.Invoke< BlockDeviceLU >( "FindQueueByITT", [| immTestTasks :> obj; src1 :> obj; ( itt_me.fromPrim 5u ) :> obj; |] ) :?> int
        Assert.StrictEqual( -1, r3 )

        let r4 =
            PrivateCaller.Invoke< BlockDeviceLU >( "FindQueueByITT", [| immTestTasks :> obj; src2 :> obj; ( itt_me.fromPrim 5u ) :> obj; |] ) :?> int
        Assert.StrictEqual( 5, r4 )

    [<Fact>]
    member _.FindQueueByITT_002() =
        let tasks = ImmutableArray< BDTaskStat >.Empty
        let source = BlockDeviceLU_Test.cmdSource()
        let r1 =
            PrivateCaller.Invoke< BlockDeviceLU >( "FindQueueByITT", [| tasks :> obj; source :> obj; ( itt_me.fromPrim 0u ) :> obj; |] ) :?> int
        Assert.StrictEqual( -1, r1 )

    [<Fact>]
    member this.CheckOverlappedTask_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        pc.Invoke( "CheckOverlappedTask", ImmutableArray< BDTaskStat >.Empty, source, itt_me.fromPrim 0u ) |> ignore

    [<Fact>]
    member this.CheckOverlappedTask_002() =
        let mutable cnt = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        let testTasks = [|
            for i = 0 to 15 do
                yield
                    BDTaskStat.TASK_STAT_Running(
                        new CBlockDeviceTask_Stub(
                            p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim ( uint32 i ) ),
                            p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                            p_GetSource = ( fun () -> source ),
                            p_NotifyTerminate = ( fun flg ->
                                Assert.False( flg )
                                cnt <- cnt + 1
                            )
                        ) :> IBlockDeviceTask
                    )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }

        let x =
            Assert.Throws<SCSIACAException>( fun _ ->
                pc.Invoke( "CheckOverlappedTask", testTasks.ToImmutableArray(), source, itt_me.fromPrim 0u ) |> ignore
            )
        Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, x.Status )

    [<Fact>]
    member this.CheckOverlappedTask_003() =
        let mutable cnt = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        let testTasks = [|
            for i = 0 to 15 do
                yield
                    BDTaskStat.TASK_STAT_Running(
                        new CBlockDeviceTask_Stub(
                            p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim ( uint32 i ) ),
                            p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                            p_GetSource = ( fun () -> source ),
                            p_NotifyTerminate = ( fun flg ->
                                Assert.False( flg )
                                cnt <- cnt + 1
                            )
                        ) :> IBlockDeviceTask
                    )
        |]
        pc.Invoke( "CheckOverlappedTask", testTasks.ToImmutableArray(), source, itt_me.fromPrim 0xFFFFFFFFu ) |> ignore


    [<Fact>]
    member this.CheckDuplicateACATask_001() =
        let media, sm, lu = this.createBlockDevice()
        let pc = new PrivateCaller( lu )
        Assert.False( pc.Invoke( "CheckDuplicateACATask", ImmutableArray< BDTaskStat >.Empty ) :?> bool )

    [<Fact>]
    member this.CheckDuplicateACATask_002() =
        let media, sm, lu = this.createBlockDevice()
        let pc = new PrivateCaller( lu )
        let testTasks = [|
            for i = 0 to 15 do
                yield
                    BDTaskStat.TASK_STAT_Running(
                        new CBlockDeviceTask_Stub(
                            p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                            p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
                        ) :> IBlockDeviceTask
                    )
            yield
                BDTaskStat.TASK_STAT_Running(
                    new CBlockDeviceTask_Stub(
                        p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                        p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
                    ) :> IBlockDeviceTask
                )
        |]
        Assert.True( pc.Invoke( "CheckDuplicateACATask", testTasks.ToImmutableArray() ) :?> bool )

    [<Fact>]
    member this.CheckDuplicateACATask_003() =
        let media, sm, lu = this.createBlockDevice()
        let pc = new PrivateCaller( lu )
        let testTasks = [|
            for i = 0 to 15 do
                yield
                    BDTaskStat.TASK_STAT_Running(
                        new CBlockDeviceTask_Stub(
                            p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask )
                        ) :> IBlockDeviceTask
                    )
        |]
        Assert.False( pc.Invoke( "CheckDuplicateACATask", testTasks.ToImmutableArray() ) :?> bool )


    [<Fact>]
    member this.CheckDuplicateACATask_004() =
        let media, sm, lu = this.createBlockDevice()
        let pc = new PrivateCaller( lu )
        let testTasks = [|
            for i = 0 to 15 do
                yield
                    BDTaskStat.TASK_STAT_Running(
                        new CBlockDeviceTask_Stub(
                            p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                            p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
                        ) :> IBlockDeviceTask
                    )
        |]
        Assert.False( pc.Invoke( "CheckDuplicateACATask", testTasks.ToImmutableArray() ) :?> bool )

    [<Fact>]
    member this.AddNewScsiTaskToQueue_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK
        let cdb = { OperationCode = 0uy; Control = 0uy }
        let scsiData : SCSIDataOutPDU list = [
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 10 };
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 20 };
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 30 };
        ]
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueSome( 
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        let queue2 =
            pc.Invoke( "AddNewScsiTaskToQueue", source :> obj, scsiCmd :> obj, cdb :> obj, scsiData :> obj, queue1 ) :?> TaskSet

        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.InternalTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> SendErrorStatusTask
        Assert.StrictEqual( 60u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )

        let pc_task = new PrivateCaller( wt )
        let status = pc_task.GetField( "m_StatCode" ) :?> ScsiCmdStatCd
        Assert.StrictEqual( ScsiCmdStatCd.ACA_ACTIVE, status )
        let respCode = pc_task.GetField( "m_RespCode" ) :?> iScsiSvcRespCd
        Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, respCode )

    [<Fact>]
    member this.AddNewScsiTaskToQueue_002() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK
        let cdb = { OperationCode = 0uy; Control = 0uy }
        let scsiData : SCSIDataOutPDU list = [
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 10 };
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 20 };
        ]

        let testTask =
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                    p_GetSource = ( fun () -> source )
                ) :> IBlockDeviceTask
            )
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty.Add testTask;
            ACA = ValueSome( 
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }

        let queue2 =
            pc.Invoke( "AddNewScsiTaskToQueue", source :> obj, scsiCmd :> obj, cdb :> obj, scsiData :> obj, queue1 ) :?> TaskSet

        Assert.StrictEqual( 2, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.InternalTask, ( BDTaskStat.getTask queue2.Queue.[1] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[1] ) :?> SendErrorStatusTask
        Assert.StrictEqual( 30u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )

        let pc_task = new PrivateCaller( wt )
        let status = pc_task.GetField( "m_StatCode" ) :?> ScsiCmdStatCd
        Assert.StrictEqual( ScsiCmdStatCd.ACA_ACTIVE, status )
        let respCode = pc_task.GetField( "m_RespCode" ) :?> iScsiSvcRespCd
        Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, respCode )

    [<Fact>]
    member this.AddNewScsiTaskToQueue_003() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsiCmd = {
            BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK with
                InitiatorTaskTag = itt_me.fromPrim 0xAABBCCDDu;
        }
        let cdb = { OperationCode = 0uy; Control = 0uy }
        let scsiData : SCSIDataOutPDU list = [
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 10 };
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 20 };
        ]

        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueSome( 
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }

        let queue2 =
            pc.Invoke( "AddNewScsiTaskToQueue", source :> obj, scsiCmd :> obj, cdb :> obj, scsiData :> obj, queue1 ) :?> TaskSet

        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.ScsiTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> ScsiTask
        Assert.StrictEqual( 30u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )
        let pc_task = new PrivateCaller( wt )
        let resultpdu = pc_task.GetField( "m_Command" ) :?> SCSICommandPDU
        Assert.StrictEqual( itt_me.fromPrim 0xAABBCCDDu, resultpdu.InitiatorTaskTag )

    [<Fact>]
    member this.AddNewScsiTaskToQueue_004() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK
        let cdb = { OperationCode = 0uy; Control = 0uy }
        let scsiData : SCSIDataOutPDU list = [
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 15 };
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 20 };
        ]

        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueSome( 
                new ITNexus( "INIT2", isid_me.fromElem 1uy 2uy 3us 4uy 5us, "TARG6", tpgt_me.fromPrim 7us ),
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }

        let queue2 =
            pc.Invoke( "AddNewScsiTaskToQueue", source :> obj, scsiCmd :> obj, cdb :> obj, scsiData :> obj, queue1 ) :?> TaskSet

        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.InternalTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> SendErrorStatusTask
        Assert.StrictEqual( 35u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )
        let pc_task = new PrivateCaller( wt )
        let status = pc_task.GetField( "m_StatCode" ) :?> ScsiCmdStatCd
        Assert.StrictEqual( ScsiCmdStatCd.ACA_ACTIVE, status )
        let respCode = pc_task.GetField( "m_RespCode" ) :?> iScsiSvcRespCd
        Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, respCode )

    [<Fact>]
    member this.AddNewScsiTaskToQueue_005() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsiCmd = { BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK with DataSegment = PooledBuffer.Rent 5 }
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let scsiData : SCSIDataOutPDU list = [
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 20 };
        ]

        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueSome( 
                new ITNexus( "INIT2", isid_me.fromElem 1uy 2uy 3us 4uy 5us, "TARG6", tpgt_me.fromPrim 7us ),
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }

        let queue2 =
            pc.Invoke( "AddNewScsiTaskToQueue", source :> obj, scsiCmd :> obj, cdb :> obj, scsiData :> obj, queue1 ) :?> TaskSet

        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.InternalTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> SendErrorStatusTask
        Assert.StrictEqual( 25u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )
        let pc_task = new PrivateCaller( wt )
        let status = pc_task.GetField( "m_StatCode" ) :?> ScsiCmdStatCd
        Assert.StrictEqual( ScsiCmdStatCd.ACA_ACTIVE, status )
        let respCode = pc_task.GetField( "m_RespCode" ) :?> iScsiSvcRespCd
        Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, respCode )

    [<Fact>]
    member this.AddNewScsiTaskToQueue_006() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK
        let cdb = { OperationCode = 0uy; Control = 0x00uy }
        let scsiData : SCSIDataOutPDU list = [
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 10 };
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 20 };
        ]

        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueSome( 
                new ITNexus( "INIT2", isid_me.fromElem 1uy 2uy 3us 4uy 5us, "TARG6", tpgt_me.fromPrim 7us ),
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }

        let queue2 =
            pc.Invoke( "AddNewScsiTaskToQueue", source :> obj, scsiCmd :> obj, cdb :> obj, scsiData :> obj, queue1 ) :?> TaskSet

        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.InternalTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> SendErrorStatusTask
        Assert.StrictEqual( 30u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )
        let pc_task = new PrivateCaller( wt )
        let status = pc_task.GetField( "m_StatCode" ) :?> ScsiCmdStatCd
        Assert.StrictEqual( ScsiCmdStatCd.BUSY, status )
        let respCode = pc_task.GetField( "m_RespCode" ) :?> iScsiSvcRespCd
        Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, respCode )

    [<Fact>]
    member this.AddNewScsiTaskToQueue_007() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK
        let cdb = { OperationCode = 0uy; Control = 0x00uy }
        let scsiData : SCSIDataOutPDU list = []
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueNone;
        }

        let x =
            Assert.Throws<SCSIACAException>( fun _ ->
                pc.Invoke( "AddNewScsiTaskToQueue", source :> obj, scsiCmd :> obj, cdb :> obj, scsiData :> obj, queue1 ) |> ignore
            )
        Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, x.Status )
        Assert.StrictEqual( SenseKeyCd.ILLEGAL_REQUEST, x.SenseKey )
        Assert.StrictEqual( ASCCd.INVALID_MESSAGE_ERROR, x.ASC )

    [<Fact>]
    member this.AddNewScsiTaskToQueue_008() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsiCmd = {
            BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK with
                InitiatorTaskTag = itt_me.fromPrim 0xAABBCCDDu;
        }
        let cdb = { OperationCode = 0uy; Control = 0uy }
        let scsiData : SCSIDataOutPDU list = [
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 10 };
            { BlockDeviceLU_Test.defaultDataOutPDU with DataSegment = PooledBuffer.Rent 20 };
        ]
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueNone;
        }

        let queue2 =
            pc.Invoke( "AddNewScsiTaskToQueue", source :> obj, scsiCmd :> obj, cdb :> obj, scsiData :> obj, queue1 ) :?> TaskSet

        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.ScsiTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> ScsiTask
        Assert.StrictEqual( 30u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )
        let pc_task = new PrivateCaller( wt )
        let resultpdu = pc_task.GetField( "m_Command" ) :?> SCSICommandPDU
        Assert.StrictEqual( itt_me.fromPrim 0xAABBCCDDu, resultpdu.InitiatorTaskTag )

    [<Fact>]
    member this.AddNewScsiTaskToQueue_009() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let testTask =
            BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 0u ),
                    p_GetSource = ( fun () -> source )
                )
            )
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty.Add testTask;
            ACA = ValueNone;
        }
        let scsiCmd = {
            BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK with
                InitiatorTaskTag = itt_me.fromPrim 0u;
        }
        let cdb = { OperationCode = 0uy; Control = 0uy }
        let scsiData : SCSIDataOutPDU list = []
        
        let x =
            Assert.Throws<SCSIACAException>( fun _ ->
                pc.Invoke( "AddNewScsiTaskToQueue", source :> obj, scsiCmd :> obj, cdb :> obj, scsiData :> obj, queue1 ) |> ignore
            )
        Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, x.Status )
        Assert.StrictEqual( SenseKeyCd.ABORTED_COMMAND, x.SenseKey )
        Assert.StrictEqual( ASCCd.OVERLAPPED_COMMANDS_ATTEMPTED, x.ASC )

    // If an ACA exception occurs in an internal task, the LU reset is performed.
    [<Fact>]
    member this.EstablishNewACAStatus_001() =
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let exp = BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK

        media.p_Terminate <- ( fun () ->
            cnt2 <- cnt2 + 1
        )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            Assert.StrictEqual( lun_me.zero, lun )
            cnt3 <- cnt3 + 1
        )
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueNone;
        }        
        try
            pc.Invoke( "EstablishNewACAStatus", source, exp, scsiCmd, 0u, true, BlockDeviceTaskType.InternalTask, queue1 ) |> ignore
            Assert.Fail __LINE__
        with
        | :? Xunit.Sdk.FailException -> reraise();
        | _ as x ->
            ()

    // Statuses other than CHECK_CONDITION should never be reported by exception.
    // In this case, the content reported by the exception is sent to the initiator as is.
    [<Fact>]
    member this.EstablishNewACAStatus_002() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let exp = BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.BUSY SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK

        let w = new SemaphoreSlim(1)
        w.Wait()
        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ _ _ _ _ _ _ ->
            w.Wait()
        )
        
        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueNone;
        }
        let queue2 =
            pc.Invoke( "EstablishNewACAStatus", source, exp, scsiCmd, 99u, true, BlockDeviceTaskType.ScsiTask, queue1 ) :?> TaskSet

        // send raised exception to the initiator
        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.InternalTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> SendErrorStatusTask
        Assert.StrictEqual( 99u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )
        let pcwt = new PrivateCaller( wt )
        Assert.StrictEqual( ScsiCmdStatCd.BUSY, ( pcwt.GetField( "m_StatCode" ) :?> ScsiCmdStatCd ) )

        w.Release() |> ignore

    static member m_EstablishNewACAStatus_003_data : obj[][] = [|
        // Task type               NACA(argument), NACA(exception),             SenseKey,                   ASC,                                  ACA or CA
        [| TaskATTRCd.ACA_TASK;    true;           ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; false; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; false; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; false; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; false; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
    |]
    
    // The task(ACA/Simple) failed without an ACA being established.
    [<Theory>]
    [<MemberData( "m_EstablishNewACAStatus_003_data" )>]
    member this.EstablishNewACAStatus_003 ( taskAttr : TaskATTRCd ) ( arg_naca : bool ) ( exp_naca : bool voption ) ( sensekey : SenseKeyCd ) ( asc : ASCCd ) ( expaca : bool ) =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let exp = BlockDeviceLU_Test.defSCSIACAException exp_naca ScsiCmdStatCd.CHECK_CONDITION sensekey asc
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand taskAttr

        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueNone;
        }

        let w = new SemaphoreSlim(1)
        w.Wait()
        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ _ _ _ _ _ _ ->
            w.Wait()
        )
        
        let queue2 =
            pc.Invoke( "EstablishNewACAStatus", source, exp, scsiCmd, 98u, arg_naca, BlockDeviceTaskType.ScsiTask, queue1 ) :?> TaskSet

        let waca = queue2.ACA
        if expaca then
            Assert.True( waca.IsSome )
            Assert.StrictEqual( source.I_TNexus, fst( waca.Value ) )
            Assert.True( snd( waca.Value ) = exp )
        else
            Assert.True( waca.IsNone )

        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.InternalTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> SendErrorStatusTask
        Assert.StrictEqual( 98u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )
        let pcwt = new PrivateCaller( wt )
        Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, ( pcwt.GetField( "m_StatCode" ) :?> ScsiCmdStatCd ) )
        let senseData = pcwt.GetField( "m_SenseData" ) :?> SenseData option
        Assert.StrictEqual( sensekey, senseData.Value.SenseKey )
        Assert.StrictEqual( asc, senseData.Value.ASC )

        w.Release() |> ignore


    static member m_EstablishNewACAStatus_009_data : obj[][] = [|
        // Task type               NACA(argument), NACA(exception),             SenseKey,                   ASC,                                  ACA or CA
        [| TaskATTRCd.ACA_TASK;    true;           ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; false; |]
        [| TaskATTRCd.ACA_TASK;    true;           ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; false; |]
        [| TaskATTRCd.ACA_TASK;    false;          ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; false; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; true; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; true; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.SIMPLE_TASK; true;           ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; true; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueOption<bool>.ValueNone; SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; true; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueSome true;              SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; true; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT; true; |]
        [| TaskATTRCd.SIMPLE_TASK; false;          ValueSome false;             SenseKeyCd.ILLEGAL_REQUEST; ASCCd.INVALID_COMMAND_OPERATION_CODE; true; |]
    |]

    // The task(ACA/Simple) failed while ACA was established.
    [<Theory>]
    [<MemberData( "m_EstablishNewACAStatus_009_data" )>]
    member this.EstablishNewACAStatus_009 ( taskAttr : TaskATTRCd ) ( arg_naca : bool ) ( exp_naca : bool voption ) ( sensekey : SenseKeyCd ) ( asc : ASCCd ) ( expaca : bool ) =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let exp = BlockDeviceLU_Test.defSCSIACAException exp_naca ScsiCmdStatCd.CHECK_CONDITION sensekey asc
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand taskAttr

        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueSome( 
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ABORTED_COMMAND ASCCd.ACK_NAK_TIMEOUT
            );
        }

        let w = new SemaphoreSlim(1)
        w.Wait()
        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ _ _ _ _ _ _ ->
            w.Wait()
        )
        
        let queue2 =
            pc.Invoke( "EstablishNewACAStatus", source, exp, scsiCmd, 30u, arg_naca, BlockDeviceTaskType.ScsiTask, queue1 ) :?> TaskSet

        let waca = queue2.ACA
        if taskAttr = TaskATTRCd.ACA_TASK then
            // If an ACA task fails while an ACA is established,
            // a new ACA is established or the existing ACA is cleared, depending on the value of NACA.
            if expaca then
                Assert.True( waca.IsSome )
                Assert.StrictEqual( source.I_TNexus, fst( waca.Value ) )
                Assert.True( snd( waca.Value ) = exp )
            else
                Assert.True( waca.IsNone )
        else
            // If a Simple task is received while ACA is established, the task will end with TASK_ABORTED.
            // Since it is not a CHECK_CONDITION, it will not affect the existing ACA status.
            Assert.StrictEqual( queue2.ACA, queue1.ACA )

        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.InternalTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> SendErrorStatusTask
        Assert.StrictEqual( 30u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )
        let pcwt = new PrivateCaller( wt )

        if taskAttr = TaskATTRCd.ACA_TASK then
            Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, pcwt.GetField( "m_StatCode" ) :?> ScsiCmdStatCd )
            let senseData = pcwt.GetField( "m_SenseData" ) :?> SenseData option
            Assert.StrictEqual( sensekey, senseData.Value.SenseKey )
            Assert.StrictEqual( asc, senseData.Value.ASC )
        else
            // If a Simple task is received while ACA is established, the task will end with TASK_ABORTED.
            // Since it is not a CHECK_CONDITION, it will not affect the existing ACA status.
            Assert.StrictEqual( ScsiCmdStatCd.TASK_ABORTED, pcwt.GetField( "m_StatCode" ) :?> ScsiCmdStatCd )
            let senseData = pcwt.GetField( "m_SenseData" ) :?> SenseData option
            Assert.True( senseData.IsNone )

        w.Release() |> ignore

    // The ACA task failed while an ACA was established for another initiator.
    [<Fact>]
    member this.EstablishNewACAStatus_013() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let exp = BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.MEDIUM_ERROR ASCCd.AUXILIARY_MEMORY_READ_ERROR
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK    // ACA task failed

        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueSome( 
                new ITNexus( "INIT_2", isid_me.fromElem 1uy 2uy 3us 4uy 5us, "TARG_6", tpgt_me.fromPrim 7us ),
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ABORTED_COMMAND ASCCd.ACK_NAK_TIMEOUT
            );
        }

        try
            pc.Invoke( "EstablishNewACAStatus", source, exp, scsiCmd, 0u, false, BlockDeviceTaskType.ScsiTask, queue1 ) |> ignore
            Assert.Fail __LINE__
        with
        | :? Xunit.Sdk.FailException -> reraise();
        | _ ->
            ()

    // A task other than the ACA task fails while an ACA is established for another initiator.
    [<Fact>]
    member this.EstablishNewACAStatus_014() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let exp = BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.MEDIUM_ERROR ASCCd.AUXILIARY_MEMORY_READ_ERROR
        let scsiCmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.HEAD_OF_QUEUE_TASK    // Normal task failed

        let queue1 = {
            Queue = ImmutableArray< BDTaskStat >.Empty;
            ACA = ValueSome( 
                new ITNexus( "INIT_2", isid_me.fromElem 1uy 2uy 3us 4uy 5us, "TARG_6", tpgt_me.fromPrim 7us ),
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ABORTED_COMMAND ASCCd.ACK_NAK_TIMEOUT
            );
        }

        let w = new SemaphoreSlim(1)
        w.Wait()
        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ _ _ _ _ _ _ ->
            w.Wait()
        )
        
        let queue2 =
            pc.Invoke( "EstablishNewACAStatus", source, exp, scsiCmd, 0u, false, BlockDeviceTaskType.ScsiTask , queue1) :?> TaskSet

        let waca = queue2.ACA
        Assert.True( waca.IsSome )
        Assert.True(( queue2.ACA = queue1.ACA ))
        Assert.StrictEqual( 1, queue2.Queue.Length )
        Assert.StrictEqual( BlockDeviceTaskType.InternalTask, ( BDTaskStat.getTask queue2.Queue.[0] ).TaskType )
        let wt = ( BDTaskStat.getTask queue2.Queue.[0] ) :?> SendErrorStatusTask
        Assert.StrictEqual( 0u, ( wt :> IBlockDeviceTask ).ReceivedDataLength )
        let pcwt = new PrivateCaller( wt )
        Assert.StrictEqual( ScsiCmdStatCd.TASK_ABORTED, ( pcwt.GetField( "m_StatCode" ) :?> ScsiCmdStatCd ) )
        let senseData = pcwt.GetField( "m_SenseData" ) :?> SenseData option
        Assert.True( senseData.IsNone )
        
        w.Release() |> ignore

    [<Fact>]
    member this.RunSCSITask_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x00uy }
        let w = new SemaphoreSlim( 0 )
        let mutable cnt = 0
        let mutable cnt2 = 0

        let taskStub = new CBlockDeviceTask_Stub()
        taskStub.p_GetSource <- ( fun () -> source )
        taskStub.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        taskStub.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        taskStub.p_GetCDB <- ( fun () -> ValueSome cdb )
        taskStub.p_Execute <- ( fun () ->
            let f1() = task{
                cnt <- cnt + 1
                w.Release() |> ignore
            }
            let f2 ( ots : TaskSet ) =
                cnt2 <- cnt2 + 1
                ots
            f1, f2
        )

        m_TaskSetQueue.Enqueue( fun () ->
            let struct( nextStat, updateF ) =
                pc.Invoke( "RunSCSITask", taskStub ) :?> struct( BDTaskStat * ( TaskSet -> TaskSet ) )
            match nextStat with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | _ -> ()
            updateF( { Queue = ImmutableArray.Empty; ACA = ValueNone }  ) |> ignore
        )

        Assert.True(( w.Wait 100000 ))
        Assert.StrictEqual( 1, cnt )
        Assert.StrictEqual( 1, cnt2 )

    [<Fact>]
    member this.RunSCSITask_002() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let w = new SemaphoreSlim( 0 )
        let mutable cnt = 0
        let mutable cnt2 = 0

        let taskStub = new CBlockDeviceTask_Stub()
        taskStub.p_GetSource <- ( fun () -> source )
        taskStub.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        taskStub.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.InternalTask )
        taskStub.p_GetCDB <- ( fun () -> ValueNone )
        taskStub.p_Execute <- ( fun () ->
            let f1() = task{
                cnt <- cnt + 1
                w.Release() |> ignore
            }
            let f2 ( ots : TaskSet ) =
                cnt2 <- cnt2 + 1
                ots
            f1, f2
        )

        m_TaskSetQueue.Enqueue( fun () ->
            let struct( nextStat, updateF ) =
                pc.Invoke( "RunSCSITask", taskStub ) :?> struct( BDTaskStat * ( TaskSet -> TaskSet ) )
            match nextStat with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | _ -> ()
            updateF( { Queue = ImmutableArray.Empty; ACA = ValueNone }  ) |> ignore
        )

        Assert.True(( w.Wait 100000 ))
        Assert.StrictEqual( 1, cnt )
        Assert.StrictEqual( 1, cnt2 )

    [<Fact>]
    member this.RunSCSITask_003() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let ua = pc.GetField( "m_UnitAttention" ) :?> ConcurrentDictionary< string, SCSIACAException >
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let w1 = new SemaphoreSlim( 0 )
        let mutable cnt = 0

        let taskStub = new CBlockDeviceTask_Stub()
        taskStub.p_GetSource <- ( fun () -> source )
        taskStub.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        taskStub.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        taskStub.p_GetCDB <- ( fun () -> ValueSome cdb )
        taskStub.p_Execute <- ( fun () ->
            Assert.Fail __LINE__
            ( fun () -> Task.FromResult() ), id
        )
        taskStub.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
        taskStub.p_GetReceivedDataLength <- ( fun () -> 0u )

        // Unit Attention is exist
        ua.TryAdd(
            source.I_TNexus.InitiatorPortName,
            BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
        )
        |> ignore

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ resp stat _ _ _ _ ->
            Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, resp )
            Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, stat )
            cnt <- cnt + 1
            w1.Release() |> ignore
        )

        m_TaskSetQueue.Enqueue( fun () ->
            let struct( nextStat, _ ) =
                pc.Invoke( "RunSCSITask", taskStub ) :?> struct( BDTaskStat * ( TaskSet -> TaskSet ) )

            match nextStat with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | TASK_STAT_Running( x ) ->
                Assert.StrictEqual( BlockDeviceTaskType.InternalTask, x.TaskType )

        )

        Assert.True(( w1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt )

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        let waca = m_TaskSet.ACA
        Assert.True( waca.IsNone )
        Assert.StrictEqual( 0, ua.Count )

    [<Fact>]
    member this.RunSCSITask_004() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let w1 = new SemaphoreSlim( 0 )
        let w2 = new SemaphoreSlim( 0 )
        let w3 = new SemaphoreSlim( 0 )
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0

        let taskStub = new CBlockDeviceTask_Stub()
        taskStub.p_GetSource <- ( fun () -> source )
        taskStub.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        taskStub.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        taskStub.p_GetCDB <- ( fun () -> ValueSome cdb )
        taskStub.p_Execute <- ( fun () ->
            let f1() = task {
                cnt1 <- cnt1 + 1
                // ACA Exception
                let ex =
                    BlockDeviceLU_Test.defSCSIACAException
                        ValueNone
                        ScsiCmdStatCd.CHECK_CONDITION
                        SenseKeyCd.ILLEGAL_REQUEST
                        ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
                ( lu :> IInternalLU ).NotifyTerminateTaskWithException taskStub ex
                w1.Release() |> ignore
            }
            let f2 ( ots : TaskSet ) =
                cnt3 <- cnt3 + 1
                ots
            f1, f2
        )
        taskStub.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
        taskStub.p_GetReceivedDataLength <- ( fun () -> 0u )

        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add( BDTaskStat.TASK_STAT_Dormant( taskStub :> IBlockDeviceTask ) );
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ resp stat _ _ _ _ ->
            Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, resp )
            Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, stat )
            cnt2 <- cnt2 + 1
            w2.Release() |> ignore
            w3.Wait()
        )

        task {
            m_TaskSetQueue.Enqueue( fun () ->
                let struct( nextStat, updateF ) =
                    pc.Invoke( "RunSCSITask", taskStub ) :?> struct( BDTaskStat * ( TaskSet -> TaskSet ) )

                match nextStat with
                | TASK_STAT_Dormant( _ ) ->
                    Assert.Fail __LINE__
                | TASK_STAT_Running( x ) ->
                    Assert.StrictEqual( BlockDeviceTaskType.ScsiTask, x.TaskType )

                let queue2 = {
                    Queue = ImmutableArray<BDTaskStat>.Empty.Add( nextStat );
                    ACA = ValueNone;
                }
                pc.SetField( "m_TaskSet", queue2 )
                updateF( { Queue = ImmutableArray.Empty; ACA = ValueNone }  ) |> ignore
            )

            do! w1.WaitAsync()
            Assert.StrictEqual( 1, cnt1 )
            Assert.StrictEqual( 1, cnt3 )

            do! w2.WaitAsync()
            Assert.StrictEqual( 1, cnt2 )

            let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
            let waca = m_TaskSet.ACA
            Assert.True( waca.IsSome )

            Assert.True(( m_TaskSet.Queue.Length > 0 ))
            match m_TaskSet.Queue.[0] with
            | BDTaskStat.TASK_STAT_Running( x ) ->
                Assert.StrictEqual( BlockDeviceTaskType.InternalTask, x.TaskType )
            | _ ->
                Assert.Fail __LINE__

            w3.Release() |> ignore
        }
        |> Functions.RunTaskSynchronously

    [<Fact>]
    member this.RunSCSITask_005() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let w1 = new SemaphoreSlim( 0 )
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0

        let taskStub = new CBlockDeviceTask_Stub()
        taskStub.p_GetSource <- ( fun () -> source )
        taskStub.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        taskStub.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        taskStub.p_GetCDB <- ( fun () -> ValueSome cdb )
        taskStub.p_Execute <- ( fun () ->
            let f1() = task {
                cnt1 <- cnt1 + 1
                let ex = new Exception( "" )    // raise other exception( = LU Reset )
                ( lu :> IInternalLU ).NotifyTerminateTaskWithException taskStub ex
            }
            let f2 ( ots : TaskSet ) =
                cnt4 <- cnt4 + 1
                ots
            f1, f2
        )
        taskStub.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
        taskStub.p_NotifyTerminate <- ( fun flg ->
            Assert.False( flg )
        )
        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add( BDTaskStat.TASK_STAT_Dormant( taskStub :> IBlockDeviceTask ) );
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            cnt3 <- cnt3 + 1
            w1.Release() |> ignore
        )

        m_TaskSetQueue.Enqueue( fun () ->
            let struct( nextStat, updateF ) =
                pc.Invoke( "RunSCSITask", taskStub ) :?> struct( BDTaskStat * ( TaskSet -> TaskSet ) )
            match nextStat with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | TASK_STAT_Running( x ) ->
                Assert.StrictEqual( BlockDeviceTaskType.ScsiTask, x.TaskType )

            let queue2 = {
                Queue = ImmutableArray<BDTaskStat>.Empty.Add( nextStat );
                ACA = ValueNone;
            }
            pc.SetField( "m_TaskSet", queue2 )
            updateF( { Queue = ImmutableArray.Empty; ACA = ValueNone }  ) |> ignore
        )

        Assert.True(( w1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt2 )
        Assert.StrictEqual( 1, cnt3 )
        Assert.StrictEqual( 1, cnt4 )

    [<Fact>]
    member this.RunSCSITask_006() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let w1 = new SemaphoreSlim( 0 )
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt4 = 0

        let taskStub = new CBlockDeviceTask_Stub()
        taskStub.p_GetSource <- ( fun () -> source )
        taskStub.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        taskStub.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.InternalTask )
        taskStub.p_GetCDB <- ( fun () -> ValueNone )
        taskStub.p_Execute <- ( fun () ->
            let f1() = task {
                cnt1 <- cnt1 + 1
                // raise ACA exception in internal task ( it will occur LU reset )
                let ex =
                    BlockDeviceLU_Test.defSCSIACAException
                        ValueNone 
                        ScsiCmdStatCd.CHECK_CONDITION
                        SenseKeyCd.ILLEGAL_REQUEST
                        ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
                ( lu :> IInternalLU ).NotifyTerminateTaskWithException taskStub ex
            }
            let f2 ( ots : TaskSet ) =
                cnt4 <- cnt4 + 1
                ots
            f1, f2
        )
        taskStub.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
        taskStub.p_NotifyTerminate <- ( fun flg ->
            Assert.False( flg )
        )

        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add( BDTaskStat.TASK_STAT_Dormant( taskStub :> IBlockDeviceTask ) );
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            cnt3 <- cnt3 + 1
            w1.Release() |> ignore
        )

        m_TaskSetQueue.Enqueue( fun () ->
            let struct( nextStat, updateF ) =
                pc.Invoke( "RunSCSITask", taskStub ) :?> struct( BDTaskStat * ( TaskSet -> TaskSet ) )
            match nextStat with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | TASK_STAT_Running( x ) ->
                Assert.StrictEqual( BlockDeviceTaskType.InternalTask, x.TaskType )

            let queue2 = {
                Queue = ImmutableArray<BDTaskStat>.Empty.Add( nextStat );
                ACA = ValueNone;
            }
            pc.SetField( "m_TaskSet", queue2 )
            updateF( { Queue = ImmutableArray.Empty; ACA = ValueNone }  ) |> ignore
        )

        Assert.True(( w1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt2 )
        Assert.StrictEqual( 1, cnt3 )
        Assert.StrictEqual( 1, cnt4 )

    [<Fact>]
    member this.RunSCSITask_007() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let w1 = new SemaphoreSlim( 0 )

        let task2 = new CBlockDeviceTask_Stub()
        task2.p_GetSource <- ( fun () -> source )
        task2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task2.p_GetCDB <- ( fun () -> ValueSome cdb )
        task2.p_Execute <- ( fun () ->
            fun () -> task {
                cnt2 <- cnt2 + 1
                ( lu :> IInternalLU ).NotifyTerminateTask task2
                w1.Release() |> ignore
            }, id
        )
        task2.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )

        let task1 = new CBlockDeviceTask_Stub()
        task1.p_GetSource <- ( fun () -> source )
        task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task1.p_GetCDB <- ( fun () -> ValueSome cdb )
        task1.p_Execute <- ( fun () ->
            let f1() = task {
                cnt1 <- cnt1 + 1
                m_TaskSetQueue.Enqueue( fun () ->
                    let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
                    let queue2 = {
                        Queue = m_TaskSet.Queue.Add( BDTaskStat.TASK_STAT_Dormant( task2 ) );
                        ACA = ValueNone;
                    }
                    pc.SetField( "m_TaskSet", queue2 )
                )

                ( lu :> IInternalLU ).NotifyTerminateTask task1
            }
            let f2 ( ots : TaskSet ) =
                cnt3 <- cnt3 + 1
                ots
            f1, f2
        )
        task1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )

        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add( BDTaskStat.TASK_STAT_Dormant( task1 :> IBlockDeviceTask ) );
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let struct( nextStat, updateF ) =
                pc.Invoke( "RunSCSITask", task1 ) :?> struct( BDTaskStat * ( TaskSet -> TaskSet ) )
            match nextStat with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | TASK_STAT_Running( x ) ->
                Assert.True(( x = task1 ))

            let queue3 = {
                Queue = ImmutableArray<BDTaskStat>.Empty.Add( nextStat );
                ACA = ValueNone;
            }
            pc.SetField( "m_TaskSet", queue3 )
            updateF( { Queue = ImmutableArray.Empty; ACA = ValueNone }  ) |> ignore
        )

        Assert.True(( w1.Wait 100000 ))
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt2 )
        Assert.StrictEqual( 1, cnt3 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.RunSCSITask_008() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let sema1 = new SemaphoreSlim( 0 )
        let sema3 = new SemaphoreSlim( 0 )

        let taskdummy =
            new CBlockDeviceTask_Stub(
                p_GetSource = ( fun () -> source ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () -> ValueSome cdb ),
                p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
            ) :> IBlockDeviceTask

        let taskDummyV = [|
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( taskdummy )
        |]

        let task1 = new CBlockDeviceTask_Stub()
        task1.p_GetSource <- ( fun () -> source )
        task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task1.p_GetCDB <- ( fun () -> ValueSome cdb )
        task1.p_Execute <- ( fun () ->
            let f1() = task {
                cnt1 <- cnt1 + 1
                ( lu :> IInternalLU ).NotifyTerminateTask task1
                sema3.Release() |> ignore
            }
            let f2 ( ots : TaskSet ) =
                cnt2 <- cnt2 + 1
                ots
            f1, f2
        )
        task1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )

        let queue1 = {
            Queue = taskDummyV.ToImmutableArray().Add( BDTaskStat.TASK_STAT_Dormant( task1 ) );
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let struct( nextStat, updateF ) =
                pc.Invoke( "RunSCSITask", task1 ) :?> struct( BDTaskStat * ( TaskSet -> TaskSet ) )

            match nextStat with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | TASK_STAT_Running( x ) ->
                Assert.True(( x = task1 ))

            let queue2 = {
                Queue = queue1.Queue.SetItem( 16, nextStat )
                ACA = ValueNone;
            }
            pc.SetField( "m_TaskSet", queue2 )
            sema1.Release() |> ignore
            updateF( { Queue = ImmutableArray.Empty; ACA = ValueNone }  ) |> ignore
        )
        Assert.True(( sema1.Wait 100000 ))
        Assert.True(( sema3.Wait 100000 ))

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.StrictEqual( 16, m_TaskSet.Queue.Length )
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt2 )

    [<Fact>]
    member this.RunSCSITask_009() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let w = new SemaphoreSlim( 0 )

        let rec task1() =
            let t = new CBlockDeviceTask_Stub()
            t.p_GetSource <- ( fun () -> source )
            t.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
            t.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
            t.p_GetCDB <- ( fun () -> ValueSome cdb )
            t.p_Execute <- ( fun () ->
                let f1() = task {
                    if cnt1 < 10000 then
                        cnt1 <- cnt1 + 1

                        m_TaskSetQueue.Enqueue( fun () ->
                            let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
                            let queue2 = {
                                Queue = m_TaskSet.Queue.Add( BDTaskStat.TASK_STAT_Dormant( task1() ) )
                                ACA = ValueNone;
                            }
                            pc.SetField( "m_TaskSet", queue2 )
                        )

                        ( lu :> IInternalLU ).NotifyTerminateTask t
                    else
                        ( lu :> IInternalLU ).NotifyTerminateTask t
                        w.Release() |> ignore
                }
                let f2 ( ots : TaskSet ) =
                    cnt2 <- cnt2 + 1
                    ots
                f1, f2
            )
            t.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK )
            t

        let testTask1 = task1()
        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add( BDTaskStat.TASK_STAT_Dormant( testTask1 ) );
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let struct( nextStat, updateF ) =
                pc.Invoke( "RunSCSITask", testTask1 ) :?> struct( BDTaskStat * ( TaskSet -> TaskSet ) )
            match nextStat with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | TASK_STAT_Running( x ) ->
                Assert.StrictEqual( BlockDeviceTaskType.ScsiTask, x.TaskType )

            let queue1 = {
                Queue = ImmutableArray<BDTaskStat>.Empty.Add( nextStat );
                ACA = ValueNone;
            }
            pc.SetField( "m_TaskSet", queue1 )
            updateF( { Queue = ImmutableArray.Empty; ACA = ValueNone }  ) |> ignore
        )
        Assert.True(( w.Wait 100000 ))

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 1000 do
            Thread.Sleep 10
        Assert.True(( wcnt < 1000 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue
        Assert.StrictEqual( 10000, cnt1 )
        Assert.StrictEqual( 10001, cnt2 )

    [<Fact>]
    member this.StartExecutableSCSITasks_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let sema1 = new SemaphoreSlim( 0 )

        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty;
            ACA = ValueSome( 
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 =  pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            Assert.Empty queue2.Queue
            let waca = queue2.ACA
            Assert.True(( waca.IsSome ))
            pc.SetField( "m_TaskSet", queue2 )
            sema1.Release() |> ignore
        )
        Assert.True(( sema1.Wait 100000 ))

    [<Fact>]
    member this.StartExecutableSCSITasks_002() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let mutable cnt1 = 0
        let w = new SemaphoreSlim(1)

        w.Wait()

        let task1 = new CBlockDeviceTask_Stub()
        task1.p_GetSource <- ( fun () -> source )
        task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.InternalTask )
        task1.p_GetCDB <- ( fun () -> ValueNone )
        task1.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task1
                cnt1 <- cnt1 + 1
                w.Release() |> ignore
            }, id
        )
        task1.p_GetACANoncompliant <- ( fun () -> true )   // InternalTask always must return true.

        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add( BDTaskStat.TASK_STAT_Dormant( task1 ) );
            ACA = ValueSome(
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            Assert.StrictEqual( 1, queue2.Queue.Length )
            match queue2.Queue.[0] with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | TASK_STAT_Running( x ) ->
                Assert.StrictEqual( BlockDeviceTaskType.InternalTask, x.TaskType )
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )


    [<Fact>]
    member this.StartExecutableSCSITasks_003() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w = new SemaphoreSlim( 0 )

        let task1 = new CBlockDeviceTask_Stub()
        task1.p_GetSource <- ( fun () -> source )
        task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task1.p_GetCDB <- ( fun () -> ValueSome cdb )
        task1.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task1
                cnt1 <- cnt1 + 1
                w.Release() |> ignore
            }, id
        )
        task1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
        task1.p_GetACANoncompliant <- ( fun () -> false )

        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add( BDTaskStat.TASK_STAT_Dormant( task1 ) );
            ACA = ValueSome(
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            Assert.StrictEqual( 1, queue2.Queue.Length )
            match queue2.Queue.[0] with
            | TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | TASK_STAT_Running( x ) ->
                Assert.StrictEqual( BlockDeviceTaskType.ScsiTask, x.TaskType )
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )


    [<Fact>]
    member this.StartExecutableSCSITasks_004() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w = new SemaphoreSlim( 0 )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetSource = ( fun () -> source ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetCDB = ( fun () -> ValueSome cdb ),
                    p_Execute = ( fun () ->
                        Assert.Fail __LINE__
                        ( fun () -> Task.FromResult() ), id
                    ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK ),
                    p_GetACANoncompliant = ( fun () -> false )
                ) :> IBlockDeviceTask
            );
            yield BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetSource = ( fun () -> source ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                    p_GetCDB = ( fun () -> ValueNone ),
                    p_Execute = ( fun () ->
                        Assert.Fail __LINE__
                        ( fun () -> Task.FromResult() ), id
                    ),
                    p_GetACANoncompliant = ( fun () -> true )   // InternalTask always must return true.
                ) :> IBlockDeviceTask
            );
            for i = 2 to 15 do
                let task3 = new CBlockDeviceTask_Stub()
                task3.p_GetSource <- ( fun () -> source )
                task3.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
                task3.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.InternalTask )
                task3.p_GetCDB <- ( fun () -> ValueNone )
                task3.p_Execute <- ( fun () ->
                    fun () -> task {
                        ( lu :> IInternalLU ).NotifyTerminateTask task3
                        let wcnt = Interlocked.Increment( &cnt1 )
                        if wcnt >= 14 then
                            w.Release() |> ignore
                    }, id
                )
                task3.p_GetACANoncompliant <- ( fun () -> true )   // InternalTask always must return true.
                yield BDTaskStat.TASK_STAT_Dormant( task3 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueSome(
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            Assert.StrictEqual( 16, queue2.Queue.Length )
            for i = 2 to 15 do
                match queue2.Queue.[i] with
                | TASK_STAT_Dormant( _ ) ->
                    Assert.Fail __LINE__
                | TASK_STAT_Running( x ) ->
                    Assert.StrictEqual( BlockDeviceTaskType.InternalTask, x.TaskType )
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.StrictEqual( 14, cnt1 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Equal( m_TaskSet.Queue.Length, 2 )

    [<Fact>]
    member this.StartExecutableSCSITasks_005() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w = new SemaphoreSlim( 0 )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetSource = ( fun () -> source ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetCDB = ( fun () -> ValueSome cdb ),
                    p_Execute = ( fun () ->
                        Assert.Fail __LINE__
                        ( fun () -> Task.FromResult() ), id
                    ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK ),
                    p_GetACANoncompliant = ( fun () -> false )
                ) :> IBlockDeviceTask
            );
            yield BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetSource = ( fun () -> source ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.InternalTask ),
                    p_GetCDB = ( fun () -> ValueNone ),
                    p_Execute = ( fun () ->
                        Assert.Fail __LINE__
                        ( fun () -> Task.FromResult() ), id
                    ),
                    p_GetACANoncompliant = ( fun () -> true )   // InternalTask always must return true.
                ) :> IBlockDeviceTask
            );

            for i = 2 to 15 do
                let task3 = new CBlockDeviceTask_Stub()
                task3.p_GetSource <- ( fun () -> source )
                task3.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
                task3.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
                task3.p_GetCDB <- ( fun () -> ValueSome cdb )
                task3.p_Execute <- ( fun () ->
                    fun () -> task {
                        ( lu :> IInternalLU ).NotifyTerminateTask task3
                        let wcnt = Interlocked.Increment( &cnt1 )
                        if wcnt >= 14 then
                            w.Release() |> ignore
                    }, id
                )
                task3.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
                task3.p_GetACANoncompliant <- ( fun () -> false )
                yield BDTaskStat.TASK_STAT_Dormant( task3 )
        |]

        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueSome(
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet

            Assert.StrictEqual( 16, queue2.Queue.Length )
            for i = 2 to 15 do
                match queue2.Queue.[i] with
                | TASK_STAT_Dormant( _ ) ->
                    Assert.Fail __LINE__
                | TASK_STAT_Running( x ) ->
                    Assert.StrictEqual( BlockDeviceTaskType.ScsiTask, x.TaskType )
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.Equal( 14, cnt1 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Equal( 2, m_TaskSet.Queue.Length )

    [<Fact>]
    member this.StartExecutableSCSITasks_006() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w = new SemaphoreSlim( 0 )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Dormant(
                new CBlockDeviceTask_Stub(
                    p_GetSource = ( fun () -> source ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetCDB = ( fun () -> ValueSome cdb ),
                    p_Execute = ( fun () ->
                        Assert.Fail __LINE__
                        ( fun () -> Task.FromResult() ), id
                    ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.HEAD_OF_QUEUE_TASK ),
                    p_GetACANoncompliant = ( fun () -> false )
                ) :> IBlockDeviceTask
            );
            let task2 =
                new CBlockDeviceTask_Stub(
                    p_GetSource = ( fun () -> source ),
                    p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                    p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                    p_GetCDB = ( fun () -> ValueSome cdb ),
                    p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK ),
                    p_GetACANoncompliant = ( fun () -> false )
                )
            task2.p_Execute <- ( fun () ->
                fun () -> task {
                    ( lu :> IInternalLU ).NotifyTerminateTask task2
                    cnt1 <- cnt1 + 1
                    w.Release() |> ignore
                }, id
            )
            yield BDTaskStat.TASK_STAT_Dormant( task2 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueSome(
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )

    [<Fact>]
    member this.StartExecutableSCSITasks_007() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w = new SemaphoreSlim( 0 )

        let task1 =
            new CBlockDeviceTask_Stub(
                p_GetSource = ( fun () -> source ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () -> ValueSome cdb ),
                p_Execute = ( fun () ->
                    Assert.Fail __LINE__
                    ( fun () -> Task.FromResult() ), id
                ),
                p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ORDERED_TASK ),
                p_GetACANoncompliant = ( fun () -> false )
            ) :> IBlockDeviceTask
        let task2 = new CBlockDeviceTask_Stub()
        task2.p_GetSource <- ( fun () -> source )
        task2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task2.p_GetCDB <- ( fun () -> ValueSome cdb )
        task2.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task2
                cnt1 <- cnt1 + 1
                w.Release() |> ignore
            }, id
        )
        task2.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
        task2.p_GetACANoncompliant <- ( fun () -> false )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Dormant( task1 )
            yield BDTaskStat.TASK_STAT_Dormant( task2 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueSome(
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )

    [<Fact>]
    member this.StartExecutableSCSITasks_008() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w = new SemaphoreSlim( 0 )

        let task1 =
            new CBlockDeviceTask_Stub(
                p_GetSource = ( fun () -> source ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () -> ValueSome cdb ),
                p_Execute = ( fun () ->
                    Assert.Fail __LINE__
                    ( fun () -> Task.FromResult() ), id
                ),
                p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK ),
                p_GetACANoncompliant = ( fun () -> false )
            ) :> IBlockDeviceTask
        let task2 = new CBlockDeviceTask_Stub()
        task2.p_GetSource <- ( fun () -> source )
        task2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task2.p_GetCDB <- ( fun () -> ValueSome cdb )
        task2.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task2
                cnt1 <- cnt1 + 1
                w.Release() |> ignore
            }, id
        )
        task2.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
        task2.p_GetACANoncompliant <- ( fun () -> false )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Dormant( task1 )
            yield BDTaskStat.TASK_STAT_Dormant( task2 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueSome(
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )

    [<Fact>]
    member this.StartExecutableSCSITasks_009() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w = new SemaphoreSlim( 0 )

        let task1 =
            new CBlockDeviceTask_Stub(
                p_GetSource = ( fun () -> source ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u ),
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetCDB = ( fun () -> ValueSome cdb ),
                p_Execute = ( fun () ->
                    Assert.Fail __LINE__
                    ( fun () -> Task.FromResult() ), id
                ),
                p_GetSCSICommand = ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.TAGLESS_TASK ),
                p_GetACANoncompliant = ( fun () -> false )
            ) :> IBlockDeviceTask
        let task2 = new CBlockDeviceTask_Stub()
        task2.p_GetSource <- ( fun () -> source )
        task2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task2.p_GetCDB <- ( fun () -> ValueSome cdb )
        task2.p_Execute <- ( fun () ->
            fun () -> task {
                cnt1 <- cnt1 + 1
                w.Release() |> ignore
                ( lu :> IInternalLU ).NotifyTerminateTask task2
            }, id
        )
        task2.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ACA_TASK )
        task2.p_GetACANoncompliant <- ( fun () -> false )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Dormant( task1 )
            yield BDTaskStat.TASK_STAT_Dormant( task2 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueSome(
                source.I_TNexus,
                BlockDeviceLU_Test.defSCSIACAException ValueNone ScsiCmdStatCd.CHECK_CONDITION SenseKeyCd.ILLEGAL_REQUEST ASCCd.ACCESS_DENIED_ACL_LUN_CONFLICT
            );
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )

    [<Fact>]
    member this.StartExecutableSCSITasks_010() =
        let _, _, lu = this.createBlockDevice()
        let pc = new PrivateCaller( lu )
        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty;
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )
        let queue2 =
            pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
        Assert.Empty queue2.Queue

    [<Theory>]
    [<InlineData( TaskATTRCd.TAGLESS_TASK )>]
    [<InlineData( TaskATTRCd.SIMPLE_TASK )>]
    [<InlineData( TaskATTRCd.ORDERED_TASK )>]
    [<InlineData( TaskATTRCd.HEAD_OF_QUEUE_TASK )>]
    [<InlineData( TaskATTRCd.ACA_TASK )>]
    member this.StartExecutableSCSITasks_011( attr : TaskATTRCd ) =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w = new SemaphoreSlim( 0 )

        let task1 = new CBlockDeviceTask_Stub()
        task1.p_GetSource <- ( fun () -> source )
        task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task1.p_GetCDB <- ( fun () -> ValueSome cdb )
        task1.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task1
                cnt1 <- cnt1 + 1
                w.Release() |> ignore
            }, id
        )
        task1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr )
        task1.p_GetACANoncompliant <- ( fun () -> false )

        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add( BDTaskStat.TASK_STAT_Dormant( task1 ) )
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue
        
    [<Fact>]
    member this.StartExecutableSCSITasks_012() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let mutable cnt1 = 0
        let w = new SemaphoreSlim( 0 )

        let task1 = new CBlockDeviceTask_Stub()
        task1.p_GetSource <- ( fun () -> source )
        task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.InternalTask )
        task1.p_GetCDB <- ( fun () -> ValueNone )
        task1.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task1
                cnt1 <- cnt1 + 1
                w.Release() |> ignore
            }, id
        )
        task1.p_GetACANoncompliant <- ( fun () -> true )

        let queue1 = {
            Queue = ImmutableArray<BDTaskStat>.Empty.Add( BDTaskStat.TASK_STAT_Dormant( task1 ) )
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            pc.SetField( "m_TaskSet", queue2 )
        )

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Theory>]
    [<InlineData(   0, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  true,  true )>]
    [<InlineData(   1, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  true,  true )>]
    [<InlineData(   2, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(   3, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(   4, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(   5, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  true,  true )>]
    [<InlineData(   6, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  true,  true )>]
    [<InlineData(   7, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(   8, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(   9, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  10, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  11, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  12, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  13, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  14, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  15, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  16, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  17, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  18, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  19, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  20, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  21, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  22, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  23, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  24, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  25, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  true,  true )>]
    [<InlineData(  26, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  true,  true )>]
    [<InlineData(  27, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  28, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  29, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  30, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  true,  true )>]
    [<InlineData(  31, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  true,  true )>]
    [<InlineData(  32, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  33, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  34, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  35, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  36, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  37, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  38, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  39, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  40, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  41, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  42, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  43, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  44, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  45, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  46, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  47, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  48, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  49, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  50, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  51, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  52, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  53, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  54, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  55, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  56, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  57, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  58, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  59, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  60, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  61, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  62, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  63, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  64, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  65, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  66, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  67, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  68, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  69, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  70, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  71, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  72, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  73, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  74, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  75, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  76, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  77, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  78, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  79, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  80, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  81, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  82, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  83, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  84, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  85, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  86, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  87, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  88, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  89, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  90, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  91, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  92, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  93, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  94, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  95, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  96, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  97, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  98, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  99, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData( 100, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData( 101, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData( 102, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData( 103, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData( 104, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData( 105, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData( 106, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData( 107, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData( 108, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData( 109, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData( 110, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData( 111, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData( 112, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData( 113, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData( 114, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData( 115, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData( 116, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData( 117, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData( 118, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData( 119, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData( 120, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData( 121, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData( 122, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData( 123, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData( 124, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    member this.StartExecutableSCSITasks_013
                ( caseIdx : int32 )
                ( attr1 : TaskATTRCd )
                ( attr2 : TaskATTRCd )
                ( attr3 : TaskATTRCd )
                ( task1flg : bool )
                ( task2flg : bool )
                ( task3flg : bool ) =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let w1 = new SemaphoreSlim( 0 )
        let w2 = new SemaphoreSlim( 0 )
        let w3 = new SemaphoreSlim( 0 )

        let task1 = new CBlockDeviceTask_Stub()
        task1.p_GetSource <- ( fun () -> source )
        task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task1.p_GetCDB <- ( fun () -> ValueSome cdb )
        task1.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task1
                cnt1 <- cnt1 + 1
                if task1flg then
                    w1.Release() |> ignore
                else
                    Assert.Fail __LINE__
            }, id
        )
        task1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr1 )
        task1.p_GetACANoncompliant <- ( fun () -> false )

        let task2 = new CBlockDeviceTask_Stub()
        task2.p_GetSource <- ( fun () -> source )
        task2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task2.p_GetCDB <- ( fun () -> ValueSome cdb )
        task2.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task2
                cnt2 <- cnt2 + 1
                if task2flg then
                    w2.Release() |> ignore
                else
                    Assert.Fail __LINE__
            }, id
        )
        task2.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr2 )
        task2.p_GetACANoncompliant <- ( fun () -> false )

        let task3 = new CBlockDeviceTask_Stub()
        task3.p_GetSource <- ( fun () -> source )
        task3.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task3.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task3.p_GetCDB <- ( fun () -> ValueSome cdb )
        task3.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task3
                cnt3 <- cnt3 + 1
                if task3flg then
                    w3.Release() |> ignore
                else
                    Assert.Fail __LINE__
            }, id
        )
        task3.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr3 )
        task3.p_GetACANoncompliant <- ( fun () -> false )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Dormant( task1 )
            yield BDTaskStat.TASK_STAT_Dormant( task2 )
            yield BDTaskStat.TASK_STAT_Dormant( task3 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet

            let queue3 =
                if task1flg then
                    match queue2.Queue.[0] with
                    | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    queue2
                else
                    match queue2.Queue.[0] with
                    | BDTaskStat.TASK_STAT_Running( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    {
                        queue2 with
                            Queue = queue2.Queue.SetItem ( 0, BDTaskStat.TASK_STAT_Running( task1 ) )
                    }

            let queue4 =
                if task2flg then
                    match queue3.Queue.[1] with
                    | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    queue3
                else
                    match queue3.Queue.[1] with
                    | BDTaskStat.TASK_STAT_Running( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    {
                        queue3 with
                            Queue = queue3.Queue.SetItem( 1, BDTaskStat.TASK_STAT_Running( task2 ) )
                    }

            let queue5 =
                if task3flg then
                    match queue4.Queue.[2] with
                    | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    queue4
                else
                    match queue4.Queue.[2] with
                    | BDTaskStat.TASK_STAT_Running( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    {
                        queue4 with
                            Queue = queue4.Queue.SetItem( 2, BDTaskStat.TASK_STAT_Running( task3 ) )
                    }

            pc.SetField( "m_TaskSet", queue5 )
        )


        if task1flg then
            w1.Wait()
            Assert.StrictEqual( 1, cnt1 )

        if task2flg then
            w2.Wait()
            Assert.StrictEqual( 1, cnt2 )

        if task3flg then
            w3.Wait()
            Assert.StrictEqual( 1, cnt3 )

        let widx =
            ( if task1flg then 0 else 1 ) +
            ( if task2flg then 0 else 1 ) +
            ( if task3flg then 0 else 1 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.StrictEqual( widx, m_TaskSet.Queue.Length )

    [<Theory>]
    [<InlineData(   0, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  true )>]
    [<InlineData(   1, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  true )>]
    [<InlineData(   2, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(   3, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(   4, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(   5, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  true )>]
    [<InlineData(   6, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  true )>]
    [<InlineData(   7, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(   8, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(   9, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  10, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData(  11, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData(  12, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData(  13, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData(  14, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData(  15, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData(  16, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData(  17, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  18, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  19, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  20, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData(  21, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData(  22, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  23, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  24, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  25, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  true )>]
    [<InlineData(  26, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  true )>]
    [<InlineData(  27, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  28, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  29, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  30, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  true )>]
    [<InlineData(  31, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  true )>]
    [<InlineData(  32, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  33, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  34, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  35, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData(  36, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData(  37, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData(  38, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData(  39, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData(  40, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData(  41, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData(  42, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  43, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  44, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  45, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData(  46, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData(  47, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  48, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  49, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  50, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData(  51, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData(  52, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData(  53, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData(  54, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData(  55, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData(  56, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData(  57, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData(  58, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData(  59, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData(  60, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData(  61, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData(  62, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData(  63, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData(  64, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData(  65, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData(  66, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData(  67, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  68, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  69, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  70, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData(  71, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData(  72, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  73, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  74, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  75, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData(  76, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData(  77, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData(  78, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData(  79, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData(  80, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData(  81, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData(  82, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData(  83, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData(  84, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData(  85, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData(  86, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData(  87, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData(  88, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData(  89, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData(  90, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData(  91, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData(  92, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  93, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  94, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData(  95, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData(  96, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData(  97, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData(  98, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData(  99, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData( 100, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData( 101, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData( 102, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData( 103, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData( 104, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData( 105, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData( 106, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData( 107, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData( 108, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData( 109, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData( 110, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      false, false )>]
    [<InlineData( 111, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       false, false )>]
    [<InlineData( 112, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      false, false )>]
    [<InlineData( 113, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,false, true )>]
    [<InlineData( 114, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          false, true )>]
    [<InlineData( 115, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData( 116, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData( 117, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData( 118, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData( 119, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true )>]
    [<InlineData( 120, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  false )>]
    [<InlineData( 121, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  false )>]
    [<InlineData( 122, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  false )>]
    [<InlineData( 123, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true )>]
    [<InlineData( 124, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true )>]
    member this.StartExecutableSCSITasks_014
                ( caseIdx : int32 )
                ( attr1 : TaskATTRCd )
                ( attr2 : TaskATTRCd )
                ( attr3 : TaskATTRCd )
                ( task2flg : bool )
                ( task3flg : bool ) =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let w2 = new SemaphoreSlim( 0 )
        let w3 = new SemaphoreSlim( 0 )

        let task1 = new CBlockDeviceTask_Stub()
        task1.p_GetSource <- ( fun () -> source )
        task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task1.p_GetCDB <- ( fun () -> ValueSome cdb )
        task1.p_Execute <- ( fun () ->
            Assert.Fail __LINE__
            ( fun () -> Task.FromResult() ), id
        )
        task1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr1 )
        task1.p_GetACANoncompliant <- ( fun () -> false )

        let task2 = new CBlockDeviceTask_Stub()
        task2.p_GetSource <- ( fun () -> source )
        task2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task2.p_GetCDB <- ( fun () -> ValueSome cdb )
        task2.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task2
                cnt2 <- cnt2 + 1
                if task2flg then
                    w2.Release() |> ignore
                else
                    Assert.Fail __LINE__
            }, id
        )
        task2.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr2 )
        task2.p_GetACANoncompliant <- ( fun () -> false )

        let task3 = new CBlockDeviceTask_Stub()
        task3.p_GetSource <- ( fun () -> source )
        task3.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task3.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task3.p_GetCDB <- ( fun () -> ValueSome cdb )
        task3.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task3
                cnt3 <- cnt3 + 1
                if task3flg then
                    w3.Release() |> ignore
                else
                    Assert.Fail __LINE__
            }, id
        )
        task3.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr3 )
        task3.p_GetACANoncompliant <- ( fun () -> false )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Running( task1 )
            yield BDTaskStat.TASK_STAT_Dormant( task2 )
            yield BDTaskStat.TASK_STAT_Dormant( task3 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet
            
            let queue3 =
                if task2flg then
                    match queue2.Queue.[1] with
                    | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    queue2
                else
                    match queue2.Queue.[1] with
                    | BDTaskStat.TASK_STAT_Running( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    {
                        queue2 with
                            Queue = queue2.Queue.SetItem ( 1, BDTaskStat.TASK_STAT_Running( task2 ) )
                    }

            let queue4 =
                if task3flg then
                    match queue3.Queue.[2] with
                    | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    queue3
                else
                    match queue3.Queue.[2] with
                    | BDTaskStat.TASK_STAT_Running( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    {
                        queue3 with
                            Queue = queue3.Queue.SetItem ( 2, BDTaskStat.TASK_STAT_Running( task3 ) )
                    }

            pc.SetField( "m_TaskSet", queue4 )
        )

        if task2flg then
            w2.Wait()
            Assert.StrictEqual( 1, cnt2 )

        if task3flg then
            w3.Wait()
            Assert.StrictEqual( 1, cnt3 )

        let widx =
            ( if task2flg then 0 else 1 ) +
            ( if task3flg then 0 else 1 ) + 1

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.StrictEqual( widx, m_TaskSet.Queue.Length )

    [<Theory>]
    [<InlineData(   0, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  true,  true )>]
    [<InlineData(   1, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  true,  true )>]
    [<InlineData(   2, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(   3, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(   4, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(   5, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  true,  true )>]
    [<InlineData(   6, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  true,  true )>]
    [<InlineData(   7, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(   8, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(   9, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  10, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  11, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  12, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  13, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  14, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  15, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  16, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  17, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  18, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  19, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  20, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  21, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  22, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  23, TaskATTRCd.TAGLESS_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  24, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  25, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  true,  true )>]
    [<InlineData(  26, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  true,  true )>]
    [<InlineData(  27, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  28, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  29, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  30, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  true,  true )>]
    [<InlineData(  31, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  true,  true )>]
    [<InlineData(  32, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  33, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  34, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  35, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  36, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  37, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  38, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  39, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  40, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  41, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  42, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  43, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  44, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  45, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  46, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  47, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  48, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  49, TaskATTRCd.SIMPLE_TASK,        TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  50, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  51, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  52, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  53, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  54, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  55, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  56, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  57, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  58, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  59, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  60, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  61, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  62, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  63, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  64, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  65, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  66, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  67, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  68, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  69, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  70, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  71, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  72, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  73, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  74, TaskATTRCd.ORDERED_TASK,       TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  75, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  76, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  77, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  78, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  79, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  80, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  81, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  82, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  83, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  84, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  85, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData(  86, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData(  87, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData(  88, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData(  89, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData(  90, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  91, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  92, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  93, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  94, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData(  95, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData(  96, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData(  97, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData(  98, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData(  99, TaskATTRCd.HEAD_OF_QUEUE_TASK, TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData( 100, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData( 101, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData( 102, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData( 103, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData( 104, TaskATTRCd.ACA_TASK,           TaskATTRCd.TAGLESS_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData( 105, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData( 106, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData( 107, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData( 108, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData( 109, TaskATTRCd.ACA_TASK,           TaskATTRCd.SIMPLE_TASK,       TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData( 110, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.TAGLESS_TASK,      true,  false, false )>]
    [<InlineData( 111, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.SIMPLE_TASK,       true,  false, false )>]
    [<InlineData( 112, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ORDERED_TASK,      true,  false, false )>]
    [<InlineData( 113, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  false, true )>]
    [<InlineData( 114, TaskATTRCd.ACA_TASK,           TaskATTRCd.ORDERED_TASK,      TaskATTRCd.ACA_TASK,          true,  false, true )>]
    [<InlineData( 115, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData( 116, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData( 117, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData( 118, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData( 119, TaskATTRCd.ACA_TASK,           TaskATTRCd.HEAD_OF_QUEUE_TASK,TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    [<InlineData( 120, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.TAGLESS_TASK,      true,  true,  false )>]
    [<InlineData( 121, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.SIMPLE_TASK,       true,  true,  false )>]
    [<InlineData( 122, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.ORDERED_TASK,      true,  true,  false )>]
    [<InlineData( 123, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.HEAD_OF_QUEUE_TASK,true,  true,  true )>]
    [<InlineData( 124, TaskATTRCd.ACA_TASK,           TaskATTRCd.ACA_TASK,          TaskATTRCd.ACA_TASK,          true,  true,  true )>]
    member this.StartExecutableSCSITasks_015
                ( caseIdx : int32 )
                ( attr1 : TaskATTRCd )
                ( attr2 : TaskATTRCd )
                ( attr3 : TaskATTRCd )
                ( task1flg : bool )
                ( task2flg : bool )
                ( task3flg : bool ) =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let mutable cnt3 = 0
        let mutable cnt_int_1 = 0
        let mutable cnt_int_2 = 0
        let mutable cnt_int_3 = 0
        let w1 = new SemaphoreSlim( 0 )
        let w2 = new SemaphoreSlim( 0 )
        let w3 = new SemaphoreSlim( 0 )
        let w_int_1 = new SemaphoreSlim( 0 )
        let w_int_2 = new SemaphoreSlim( 0 )
        let w_int_3 = new SemaphoreSlim( 0 )

        let task1 = new CBlockDeviceTask_Stub()
        task1.p_GetSource <- ( fun () -> source )
        task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task1.p_GetCDB <- ( fun () -> ValueSome cdb )
        task1.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task1
                cnt1 <- cnt1 + 1
                if task1flg then
                    w1.Release() |> ignore
                else
                    Assert.Fail __LINE__
            }, id
        )
        task1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr1 )
        task1.p_GetACANoncompliant <- ( fun () -> false )

        let task_int_1 = new CBlockDeviceTask_Stub()
        task_int_1.p_GetSource <- ( fun () -> source )
        task_int_1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task_int_1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.InternalTask )
        task_int_1.p_GetCDB <- ( fun () -> ValueNone )
        task_int_1.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task_int_1
                cnt_int_1 <- cnt_int_1 + 1
                w_int_1.Release() |> ignore
            }, id
        )

        let task2 = new CBlockDeviceTask_Stub()
        task2.p_GetSource <- ( fun () -> source )
        task2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task2.p_GetCDB <- ( fun () -> ValueSome cdb )
        task2.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task2
                cnt2 <- cnt2 + 1
                if task2flg then
                    w2.Release() |> ignore
                else
                    Assert.Fail __LINE__
            }, id
        )
        task2.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr2 )
        task2.p_GetACANoncompliant <- ( fun () -> false )

        let task_int_2 = new CBlockDeviceTask_Stub()
        task_int_2.p_GetSource <- ( fun () -> source )
        task_int_2.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task_int_2.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.InternalTask )
        task_int_2.p_GetCDB <- ( fun () -> ValueNone )
        task_int_2.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task_int_2
                cnt_int_2 <- cnt_int_2 + 1
                w_int_2.Release() |> ignore
            }, id
        )

        let task3 = new CBlockDeviceTask_Stub()
        task3.p_GetSource <- ( fun () -> source )
        task3.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task3.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
        task3.p_GetCDB <- ( fun () -> ValueSome cdb )
        task3.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task3
                cnt3 <- cnt3 + 1
                if task3flg then
                    w3.Release() |> ignore
                else
                    Assert.Fail __LINE__
            }, id
        )
        task3.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr3 )
        task3.p_GetACANoncompliant <- ( fun () -> false )

        let task_int_3 = new CBlockDeviceTask_Stub()
        task_int_3.p_GetSource <- ( fun () -> source )
        task_int_3.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
        task_int_3.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.InternalTask )
        task_int_3.p_GetCDB <- ( fun () -> ValueNone )
        task_int_3.p_Execute <- ( fun () ->
            fun () -> task {
                ( lu :> IInternalLU ).NotifyTerminateTask task_int_3
                cnt_int_3 <- cnt_int_3 + 1
                w_int_3.Release() |> ignore
            }, id
        )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Dormant( task1 )
            yield BDTaskStat.TASK_STAT_Dormant( task_int_1 )
            yield BDTaskStat.TASK_STAT_Dormant( task2 )
            yield BDTaskStat.TASK_STAT_Dormant( task_int_2 )
            yield BDTaskStat.TASK_STAT_Dormant( task3 )
            yield BDTaskStat.TASK_STAT_Dormant( task_int_3 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet

            let queue3 =
                if task1flg then
                    match queue2.Queue.[0] with
                    | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    queue2
                else
                    match queue2.Queue.[0] with
                    | BDTaskStat.TASK_STAT_Running( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    {
                        queue2 with
                            Queue = queue2.Queue.SetItem ( 0, BDTaskStat.TASK_STAT_Running( task1 ) )
                    }

            match queue3.Queue.[1] with
            | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | _ -> ()

            let queue4 =
                if task2flg then
                    match queue3.Queue.[2] with
                    | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    queue3
                else
                    match queue3.Queue.[2] with
                    | BDTaskStat.TASK_STAT_Running( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    {
                        queue3 with
                            Queue = queue3.Queue.SetItem ( 2, BDTaskStat.TASK_STAT_Running( task2 ) )
                    }

            match queue4.Queue.[3] with
            | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | _ -> ()

            let queue5 =
                if task3flg then
                    match queue4.Queue.[4] with
                    | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    queue4
                else
                    match queue4.Queue.[4] with
                    | BDTaskStat.TASK_STAT_Running( _ ) ->
                        Assert.Fail __LINE__
                    | _ -> ()
                    {
                        queue4 with
                            Queue = queue4.Queue.SetItem ( 4, BDTaskStat.TASK_STAT_Running( task3 ) )
                    }

            match queue5.Queue.[5] with
            | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | _ -> ()

            pc.SetField( "m_TaskSet", queue5 )
        )


        if task1flg then
            w1.Wait()
            Assert.StrictEqual( 1, cnt1 )

        if task2flg then
            w2.Wait()
            Assert.StrictEqual( 1, cnt2 )

        if task3flg then
            w3.Wait()
            Assert.StrictEqual( 1, cnt3 )

        w_int_1.Wait()
        w_int_2.Wait()
        w_int_3.Wait()
        Assert.StrictEqual( 1, cnt_int_1 )
        Assert.StrictEqual( 1, cnt_int_2 )
        Assert.StrictEqual( 1, cnt_int_3 )

        let widx =
            ( if task1flg then 0 else 1 ) +
            ( if task2flg then 0 else 1 ) +
            ( if task3flg then 0 else 1 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.StrictEqual( widx, m_TaskSet.Queue.Length )

    [<Fact>]
    member this.StartExecutableSCSITasks_016() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w1 = new SemaphoreSlim(1)
        w1.Wait()

        let testTasks = [|
            for i = 0 to 15 do
                let task1 = new CBlockDeviceTask_Stub()
                task1.p_GetSource <- ( fun () -> source )
                task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
                task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.InternalTask )
                task1.p_GetCDB <- ( fun () -> ValueNone )
                task1.p_Execute <- ( fun () ->
                    fun () -> task {
                        ( lu :> IInternalLU ).NotifyTerminateTask task1
                        let wcnt = Interlocked.Increment( &cnt1 )
                        if wcnt >= 16 then
                            w1.Release() |> ignore
                    }, id
                )
                yield BDTaskStat.TASK_STAT_Dormant( task1 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet

            for i = 0 to 15 do
                match queue2.Queue.[i] with
                | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                    Assert.Fail __LINE__
                | _ -> ()

            pc.SetField( "m_TaskSet", queue2 )
        )

        w1.Wait()
        Assert.StrictEqual( 16, cnt1 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue
            
    [<Theory>]
    [<InlineData( TaskATTRCd.TAGLESS_TASK )>]
    [<InlineData( TaskATTRCd.SIMPLE_TASK )>]
    [<InlineData( TaskATTRCd.HEAD_OF_QUEUE_TASK )>]
    [<InlineData( TaskATTRCd.ACA_TASK )>]
    member this.StartExecutableSCSITasks_017( attr : TaskATTRCd ) =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let w1 = new SemaphoreSlim( 0 )

        let testTasks = [|
            for i = 0 to 15 do
                let task1 = new CBlockDeviceTask_Stub()
                task1.p_GetSource <- ( fun () -> source )
                task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
                task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
                task1.p_GetCDB <- ( fun () -> ValueSome cdb )
                task1.p_Execute <- ( fun () ->
                    fun () -> task {
                        ( lu :> IInternalLU ).NotifyTerminateTask task1
                        let wcnt = Interlocked.Increment( &cnt1 )
                        if wcnt >= 16 then
                            w1.Release() |> ignore
                    }, id
                )
                task1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand attr )
                task1.p_GetACANoncompliant <- ( fun () -> false )
                yield BDTaskStat.TASK_STAT_Dormant( task1 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet

            for i = 0 to 15 do
                match queue2.Queue.[i] with
                | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                    Assert.Fail __LINE__
                | _ -> ()

            pc.SetField( "m_TaskSet", queue2 )
        )

        w1.Wait()
        Assert.StrictEqual( 16, cnt1 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.StartExecutableSCSITasks_018() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let m_TaskSetQueue = pc.GetField( "m_TaskSetQueue" ) :?> LambdaQueue
        let cdb = { OperationCode = 0uy; Control = 0x04uy }
        let mutable cnt1 = 0
        let taskwait = [|
            for i = 1 to 16 do
                yield new SemaphoreSlim( 0 )
        |]
        let w1 = new SemaphoreSlim( 0 )

        let testTasks = [|
            for i = 0 to 15 do
                let task1 = new CBlockDeviceTask_Stub()
                task1.p_GetSource <- ( fun () -> source )
                task1.p_GetInitiatorTaskTag <- ( fun () -> itt_me.fromPrim 1u )
                task1.p_GetTaskType <- ( fun () -> BlockDeviceTaskType.ScsiTask )
                task1.p_GetCDB <- ( fun () -> ValueSome cdb )
                task1.p_Execute <- ( fun () ->
                    fun () -> task {
                        taskwait.[cnt1].Wait()
                        cnt1 <- cnt1 + 1
                        if cnt1 < 16 then
                            taskwait.[cnt1].Release() |> ignore
                        ( lu :> IInternalLU ).NotifyTerminateTask task1
                        if cnt1 >= 16 then
                            w1.Release() |> ignore
                    }, id
                )
                task1.p_GetSCSICommand <- ( fun () -> BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.ORDERED_TASK )
                task1.p_GetACANoncompliant <- ( fun () -> false )
                yield BDTaskStat.TASK_STAT_Dormant( task1 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        taskwait.[0].Release() |> ignore

        m_TaskSetQueue.Enqueue( fun () ->
            let queue2 = pc.Invoke( "StartExecutableSCSITasks", queue1 ) :?> TaskSet

            match queue2.Queue.[0] with
            | BDTaskStat.TASK_STAT_Dormant( _ ) ->
                Assert.Fail __LINE__
            | _ -> ()

            for i = 1 to 15 do
                match queue2.Queue.[i] with
                | BDTaskStat.TASK_STAT_Running( _ ) ->
                    Assert.Fail __LINE__
                | _ -> ()

            pc.SetField( "m_TaskSet", queue2 )
        )

        w1.Wait()
        Assert.StrictEqual( 16, cnt1 )

        let mutable wcnt = 0
        while m_TaskSetQueue.RunWaitCount > 0u && wcnt < 100 do
            Thread.Sleep 10
        Assert.True(( wcnt < 100 ))

        let m_TaskSet = pc.GetField( "m_TaskSet" ) :?> TaskSet
        Assert.Empty m_TaskSet.Queue

    [<Fact>]
    member this.SCSICommand_001() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsicmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK
        let scsidata : SCSIDataOutPDU list = []

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ _ _ _ _ _ _ ->
            Assert.Fail __LINE__
        )

        pc.SetField( "m_LUResetFlag", LUResetStatus.Discarded )
        ( lu :> ILU ).SCSICommand source scsicmd scsidata

    [<Fact>]
    member this.SCSICommand_002() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsicmd = BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK
        let scsidata : SCSIDataOutPDU list = []
        let w = new SemaphoreSlim( 0 )
        let mutable cnt = 0

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ resp stat senseData _ _ _ ->
            Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, resp )
            Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, stat )
            Assert.True(( senseData.Length > 0 ))
            cnt <- cnt + 1
            w.Release() |> ignore
        )

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendOtherResponse <- ( fun _ _ _ _ ->
            Assert.Fail __LINE__
        )

        ( lu :> ILU ).SCSICommand source scsicmd scsidata

        w.Wait()
        Assert.StrictEqual( 1, cnt )

    [<Fact>]
    member this.SCSICommand_003() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let scsicmd = {
            BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK with
                ScsiCDB = [| 0uy; 0uy; 0uy; 0uy; 0uy; 0uy; |];
        }
        let scsidata : SCSIDataOutPDU list = []
        let w = new SemaphoreSlim( 0 )
        let mutable cnt2 = 0
        let mutable cnt3 = 0

        media.p_NotifyLUReset <- ( fun _ _ ->
            cnt2 <- cnt2 + 1
        )
        media.p_GetMediaIndex <- ( fun () -> mediaidx_me.zero )
        media.p_GetDescriptString <- ( fun () -> "" )
        sm.p_NotifyLUReset <- ( fun lun lu ->
            cnt3 <- cnt3 + 1
            w.Release() |> ignore
        )

        let task1 =
            new CBlockDeviceTask_Stub(
                p_GetTaskType = ( fun () -> BlockDeviceTaskType.ScsiTask ),
                p_GetSource = ( fun () -> source ),
                p_NotifyTerminate = ( fun _ -> () ),
                p_GetInitiatorTaskTag = ( fun () -> itt_me.fromPrim 1u )
            )

        let testTasks = [|
            for i = 0 to 15 do
                yield BDTaskStat.TASK_STAT_Running( task1 )
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )

        ( lu :> ILU ).SCSICommand source scsicmd scsidata

        w.Wait()
        Assert.StrictEqual( 1, cnt2 )
        Assert.StrictEqual( 1, cnt3 )

    [<Fact>]
    member this.SCSICommand_004() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let scsicmd = {
            BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK with
                ScsiCDB = [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x04uy; |]
        }
        let scsidata : SCSIDataOutPDU list = []
        let w = new SemaphoreSlim( 0 )
        let mutable cnt1 = 0
        let mutable cnt2 = 0

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ resp stat senseData resData _ _ ->
            Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, resp )
            Assert.StrictEqual( ScsiCmdStatCd.GOOD, stat )
            cnt1 <- cnt1 + 1
            w.Release() |> ignore
        )

        media.p_TestUnitReady <- ( fun itt source ->
            cnt2 <- cnt2 + 1
            ValueNone
        )

        ( lu :> ILU ).SCSICommand source scsicmd scsidata

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )
        Assert.StrictEqual( 1, cnt2 )

    [<Fact>]
    member this.SCSICommand_005() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let scsicmd = {
            BlockDeviceLU_Test.defaultSCSICommand TaskATTRCd.SIMPLE_TASK with
                ScsiCDB = [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x00uy; 0x01uy; |]
        }
        let scsidata : SCSIDataOutPDU list = []
        let w = new SemaphoreSlim( 0 )
        let mutable cnt1 = 0

        ( source.ProtocolService :?> CProtocolService_Stub ).p_SendSCSIResponse <- ( fun _ _ _ _ resp stat senseData resData _ _ ->
            Assert.StrictEqual( iScsiSvcRespCd.COMMAND_COMPLETE, resp )
            Assert.StrictEqual( ScsiCmdStatCd.CHECK_CONDITION, stat )
            cnt1 <- cnt1 + 1
            w.Release() |> ignore
        )

        ( lu :> ILU ).SCSICommand source scsicmd scsidata

        w.Wait()
        Assert.StrictEqual( 1, cnt1 )


    [<Fact>]
    member this.TaskDescStrings_001() =
        let _, _, lu = this.createBlockDevice()
        Assert.Empty( ( lu :> ILU ).TaskDescStrings )

    [<Fact>]
    member this.TaskDescStrings_002() =
        let _, _, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )
        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Dormant(
                new CBlockDeviceTask_Stub(
                    p_GetDescString = ( fun () -> "task1" )
                )
            );
            yield BDTaskStat.TASK_STAT_Running(
                new CBlockDeviceTask_Stub(
                    p_GetDescString = ( fun () -> "task2" )
                )
            );
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )
        let t = ( lu :> ILU ).TaskDescStrings
        Assert.StrictEqual( 2, t.Length )
        Assert.StrictEqual( struct( "Dormant", "task1" ), t.[0] )
        Assert.StrictEqual( struct( "Running", "task2" ), t.[1] )
        

    [<Fact>]
    member this.GetTaskQueueUsage_001() =
        let media, sm, lu = this.createBlockDevice()
        Assert.StrictEqual( 0, ( lu :> ILU ).GetTaskQueueUsage( tsih_me.fromPrim 0us ) )

    [<Fact>]
    member this.GetTaskQueueUsage_002() =
        let media, sm, lu = this.createBlockDevice()
        let source = BlockDeviceLU_Test.cmdSource()
        let pc = new PrivateCaller( lu )

        let testTasks = [|
            yield BDTaskStat.TASK_STAT_Dormant(
                new CBlockDeviceTask_Stub(
                    p_GetSource = ( fun () -> { source with TSIH = tsih_me.fromPrim 0us } )
                )
            );
            yield BDTaskStat.TASK_STAT_Dormant(
                new CBlockDeviceTask_Stub(
                    p_GetSource = ( fun () -> { source with TSIH = tsih_me.fromPrim 1us } )
                )
            );
        |]
        let queue1 = {
            Queue = testTasks.ToImmutableArray();
            ACA = ValueNone;
        }
        pc.SetField( "m_TaskSet", queue1 )
        Assert.StrictEqual( 1, ( lu :> ILU ).GetTaskQueueUsage( tsih_me.fromPrim 0us ) )
        Assert.StrictEqual( 1, ( lu :> ILU ).GetTaskQueueUsage( tsih_me.fromPrim 1us ) )
        Assert.StrictEqual( 0, ( lu :> ILU ).GetTaskQueueUsage( tsih_me.fromPrim 2us ) )
