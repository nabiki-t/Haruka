//=============================================================================
// Haruka Software Storage.
// DebugMediaTest.fs : Test cases for DebugMedia class.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.Media

//=============================================================================
// Import declaration

open System
open System.Threading.Tasks

open Xunit

open Haruka.Constants
open Haruka.IODataTypes
open Haruka.Commons
open Haruka.Test
open Haruka.Media

//=============================================================================
// Class implementation

type DebugMedia_Test () =

    ///////////////////////////////////////////////////////////////////////////
    // Common definition

    let defaultCommandSource = {
        I_TNexus = new ITNexus( "initiator", isid_me.zero, "target", tpgt_me.zero )
        CID = cid_me.zero;
        ConCounter = concnt_me.zero;
        TSIH = tsih_me.zero;
        ProtocolService = new CProtocolService_Stub() :> IProtocolService
        SessionKiller = new HKiller()
    }

    let defaultConf : TargetGroupConf.T_DebugMedia = {
        IdentNumber = mediaidx_me.fromPrim 1u;
        MediaName = "";
        Peripheral = TargetGroupConf.U_DummyMedia({
            IdentNumber = mediaidx_me.fromPrim 2u;
            MediaName = "";
        });
    }

    let SendMediaCtrl ( media : IMedia ) ( ctrl : MediaCtrlReq.T_Debug ) : MediaCtrlRes.T_Debug =
        let r1 =
            media.MediaControl( MediaCtrlReq.U_Debug( ctrl ) )
            |> Functions.RunTaskSynchronously
        match r1 with
        | MediaCtrlRes.U_Debug( x ) ->
            x
        | _ ->
            Assert.Fail __LINE__
            MediaCtrlRes.U_CounterValue( 0 )

    let AddTrap ( media : IMedia ) ( t : MediaCtrlReq.T_AddTrap ) =
        let r1 = SendMediaCtrl media ( MediaCtrlReq.U_AddTrap( t ) )
        match r1 with
        | MediaCtrlRes.U_AddTrapResult( y ) ->
            Assert.True y.Result
            Assert.StrictEqual( "", y.ErrorMessage )
        | _ ->
            Assert.Fail __LINE__

    let AddCounterAction ( num : int32 ) ( a : MediaCtrlReq.T_Event ) ( media : IMedia ) =
        AddTrap media ( {
            Event = a;
            Action = MediaCtrlReq.U_Count( num );
        })

    let GetAllTraps( media : IMedia ) =
        let r1 = SendMediaCtrl media ( MediaCtrlReq.U_GetAllTraps() )
        match r1 with
        | MediaCtrlRes.U_AllTraps( y ) ->
            y.Trap
        | _ ->
            Assert.Fail __LINE__
            []

    let GetCounterValue ( num : int32 ) ( media : IMedia ) =
        let r1 =
            SendMediaCtrl media ( MediaCtrlReq.U_GetCounterValue ( num ) )

        match r1 with
        | MediaCtrlRes.U_CounterValue( y ) ->
            y
        | _ ->
            Assert.Fail __LINE__
            -2

    let GetTaskWaitStatus ( media : IMedia ) =
        let resp3 = SendMediaCtrl media ( MediaCtrlReq.U_GetTaskWaitStatus() )
        match resp3 with
        | MediaCtrlRes.U_AllTaskWaitStatus( y ) ->
            y.TaskWaitStatus
        | _ ->
            Assert.Fail __LINE__
            []


    do
        let lock = GlbFunc.LogParamUpdateLock()
        HLogger.SetLogParameters( 100u, 100u, 0u, LogLevel.LOGLEVEL_OFF, stderr )
        lock.ReleaseMutex() |> ignore

    ///////////////////////////////////////////////////////////////////////////
    // Test cases

    [<Fact>]
    member _.Constructor_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k ->
            match c with
            | TargetGroupConf.U_DummyMedia( x ) ->
                Assert.StrictEqual( mediaidx_me.fromPrim 2u, x.IdentNumber )
            | _ ->
                Assert.Fail __LINE__
            Assert.StrictEqual( lun_me.fromPrim 1UL, lun )
            Assert.StrictEqual( 99u, m )
            stub_media
        )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 99u ) :> IMedia
        let subMedia = dm.GetSubMedia()
        Assert.StrictEqual( 1, subMedia.Length )
        Assert.True(( Functions.IsSame subMedia.Head stub_media ))

    [<Fact>]
    member _.Terminate_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let media_stub = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> media_stub )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        dm.Terminate()

    [<Fact>]
    member _.Initialize_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Initialize <- ( fun _ ->
            cnt <- cnt + 1
        )

        AddCounterAction 1 ( MediaCtrlReq.U_TestUnitReady() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        dm.Initialize()
        Assert.StrictEqual( 1, cnt )

        let r2 = GetAllTraps dm
        Assert.Empty r2

    [<Fact>]
    member _.Closing_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let media_stub = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> media_stub )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        media_stub.p_Closing <- ( fun _ ->
            cnt <- cnt + 1
        )

        AddCounterAction 1 ( MediaCtrlReq.U_TestUnitReady() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        dm.Closing()
        Assert.StrictEqual( 1, cnt )

        let r2 = GetAllTraps dm
        Assert.Empty r2

    [<Fact>]
    member _.TestUnitReady_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_TestUnitReady <- ( fun itt src ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            ValueNone
        )

        AddCounterAction 1 ( MediaCtrlReq.U_TestUnitReady() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 = dm.TestUnitReady ( itt_me.fromPrim 99u ) defaultCommandSource
        Assert.StrictEqual( ValueNone, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.TestUnitReady_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_TestUnitReady <- ( fun itt src ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            ValueNone
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Format() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 = dm.TestUnitReady ( itt_me.fromPrim 99u ) defaultCommandSource
        Assert.StrictEqual( ValueNone, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.TestUnitReady_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_TestUnitReady <- ( fun itt src ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            ValueNone
        )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            AddCounterAction i ( MediaCtrlReq.U_TestUnitReady() ) dm

        let r2 = dm.TestUnitReady ( itt_me.fromPrim 99u ) defaultCommandSource
        Assert.StrictEqual( ValueNone, r2 )
        Assert.StrictEqual( 1, cnt )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            let r4 = GetCounterValue i dm
            Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.TestUnitReady_004() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_TestUnitReady <- ( fun itt src ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            ValueNone
        )

        // Add delay action
        AddTrap dm ({
            Event = MediaCtrlReq.U_TestUnitReady();
            Action = MediaCtrlReq.U_Delay( 10000 );
        })

        let startTime = Environment.TickCount64
        let r2 = dm.TestUnitReady ( itt_me.fromPrim 99u ) defaultCommandSource
        let endTime = Environment.TickCount64
        Assert.True(( endTime - startTime < 5000 ))

        Assert.StrictEqual( ValueNone, r2 )
        Assert.StrictEqual( 1, cnt )


    [<Fact>]
    member _.ReadCapacity_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_ReadCapacity <- ( fun itt src ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            blkcnt_me.ofUInt64 123UL
        )

        AddCounterAction 1 ( MediaCtrlReq.U_ReadCapacity() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 = dm.ReadCapacity ( itt_me.fromPrim 99u ) defaultCommandSource
        Assert.StrictEqual( blkcnt_me.ofUInt64 123UL, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.ReadCapacity_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_ReadCapacity <- ( fun itt src ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            blkcnt_me.ofUInt64 123UL
        )

        AddCounterAction 1 ( MediaCtrlReq.U_TestUnitReady() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 = dm.ReadCapacity ( itt_me.fromPrim 99u ) defaultCommandSource
        Assert.StrictEqual( blkcnt_me.ofUInt64 123UL, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.ReadCapacity_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_ReadCapacity <- ( fun itt src ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            blkcnt_me.ofUInt64 123UL
        )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            AddCounterAction i ( MediaCtrlReq.U_ReadCapacity() ) dm

        let r2 = dm.ReadCapacity ( itt_me.fromPrim 99u ) defaultCommandSource
        Assert.StrictEqual( blkcnt_me.ofUInt64 123UL, r2 )
        Assert.StrictEqual( 1, cnt )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            let r4 = GetCounterValue i dm
            Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.ReadCapacity_004() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_ReadCapacity <- ( fun itt src ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            blkcnt_me.ofUInt64 123UL
        )

        // Add delay action
        AddTrap dm ({
            Event = MediaCtrlReq.U_ReadCapacity();
            Action = MediaCtrlReq.U_Delay( 10000 );
        })

        let startTime = Environment.TickCount64
        let r2 = dm.ReadCapacity ( itt_me.fromPrim 99u ) defaultCommandSource
        let endTime = Environment.TickCount64
        Assert.True(( endTime - startTime < 5000 ))

        Assert.StrictEqual( blkcnt_me.ofUInt64 123UL, r2 )
        Assert.StrictEqual( 1, cnt )

    [<Fact>]
    member _.Read_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Read <- ( fun itt src lba buf ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Read({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 10 )
            dm.Read ( itt_me.fromPrim 99u ) defaultCommandSource blkcnt_me.zero64 ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.Read_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Read <- ( fun itt src lba buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Read({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 11 )
            dm.Read ( itt_me.fromPrim 99u ) defaultCommandSource ( blkcnt_me.ofUInt64 10UL ) ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.Read_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Read <- ( fun itt src lba buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Read({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 1 )
            dm.Read ( itt_me.fromPrim 99u ) defaultCommandSource ( blkcnt_me.ofUInt64 20UL ) ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.Read_004() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Read <- ( fun itt src lba buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Read({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 1 )
            dm.Read ( itt_me.fromPrim 99u ) defaultCommandSource ( blkcnt_me.ofUInt64 21UL ) ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.Read_005() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Read <- ( fun itt src lba buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_TestUnitReady() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 1 )
            dm.Read ( itt_me.fromPrim 99u ) defaultCommandSource blkcnt_me.zero64 ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.Read_006() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Read <- ( fun itt src lba buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            AddCounterAction i ( MediaCtrlReq.U_Read({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm

        let buf = Array.zeroCreate< byte >( 512 * 1 )
        let r2 =
            dm.Read ( itt_me.fromPrim 99u ) defaultCommandSource ( blkcnt_me.ofUInt64 10UL ) ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            let r4 = GetCounterValue i dm
            Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.Read_007() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Read <- ( fun itt src lba buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        // Add delay action
        AddTrap dm ({
            Event = MediaCtrlReq.U_Read( { StartLBA = 0UL; EndLBA = UInt64.MaxValue; } );
            Action = MediaCtrlReq.U_Delay( 1000 );
        })

        let startTime = Environment.TickCount64
        let buf = Array.zeroCreate< byte >( 512 * 1 )
        let r2 =
            dm.Read ( itt_me.fromPrim 99u ) defaultCommandSource ( blkcnt_me.ofUInt64 10UL ) ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        let endTime = Environment.TickCount64
        Assert.True(( endTime - startTime >= 1000 ))

        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

    [<Fact>]
    member _.Write_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Write <- ( fun itt src lba off buf ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Write({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 10 )
            dm.Write ( itt_me.fromPrim 99u ) defaultCommandSource blkcnt_me.zero64 0UL ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.Write_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Write <- ( fun itt src lba off buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Write({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 11 )
            dm.Write ( itt_me.fromPrim 99u ) defaultCommandSource blkcnt_me.zero64 0UL ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.Write_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Write <- ( fun itt src lba off buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Write({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 1 )
            dm.Write ( itt_me.fromPrim 99u ) defaultCommandSource ( blkcnt_me.ofUInt64 20UL ) 0UL ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.Write_004() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Write <- ( fun itt src lba off buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Write({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 1 )
            dm.Write ( itt_me.fromPrim 99u ) defaultCommandSource ( blkcnt_me.ofUInt64 21UL ) 0UL ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.Write_005() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Write <- ( fun itt src lba off buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        AddCounterAction 1 ( MediaCtrlReq.U_TestUnitReady() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 =
            let buf = Array.zeroCreate< byte >( 512 * 1 )
            dm.Write ( itt_me.fromPrim 99u ) defaultCommandSource blkcnt_me.zero64 0UL ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.Write_006() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Write <- ( fun itt src lba off buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            AddCounterAction i ( MediaCtrlReq.U_Write({ StartLBA = 10UL; EndLBA = 20UL; }) ) dm

        let buf = Array.zeroCreate< byte >( 512 * 10 )
        let r2 =
            dm.Write ( itt_me.fromPrim 99u ) defaultCommandSource ( blkcnt_me.ofUInt64 10UL ) 0UL ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            let r4 = GetCounterValue i dm
            Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.Write_007() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Write <- ( fun itt src lba off buf ->
            cnt <- cnt + 1
            Task.FromResult 112
        )

        // Add delay action
        AddTrap dm ({
            Event = MediaCtrlReq.U_Write( { StartLBA = 0UL; EndLBA = UInt64.MaxValue; } );
            Action = MediaCtrlReq.U_Delay( 1000 );
        })

        let startTime = Environment.TickCount64
        let buf = Array.zeroCreate< byte >( 512 * 10 )
        let r2 =
            dm.Write ( itt_me.fromPrim 99u ) defaultCommandSource ( blkcnt_me.ofUInt64 10UL ) 0UL ( ArraySegment( buf, 0, buf.Length ) )
            |> Functions.RunTaskSynchronously

        let endTime = Environment.TickCount64
        Assert.True(( endTime - startTime >= 1000 ))

        Assert.StrictEqual( 112, r2 )
        Assert.StrictEqual( 1, cnt )

    [<Fact>]
    member _.Format_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Format<- ( fun itt src ->
            Assert.StrictEqual( itt_me.fromPrim 99u, itt )
            Assert.True( Functions.IsSame src defaultCommandSource )
            cnt <- cnt + 1
            Task.FromResult ()
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Format() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        dm.Format ( itt_me.fromPrim 99u ) defaultCommandSource
        |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.Format_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Format<- ( fun itt src ->
            cnt <- cnt + 1
            Task.FromResult ()
        )

        AddCounterAction 1 ( MediaCtrlReq.U_TestUnitReady() ) dm
        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        dm.Format ( itt_me.fromPrim 99u ) defaultCommandSource
        |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 1, cnt )

        let r3 = GetAllTraps dm
        Assert.StrictEqual( 1, r3.Length )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.Format_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Format<- ( fun itt src ->
            cnt <- cnt + 1
            Task.FromResult ()
        )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            AddCounterAction i ( MediaCtrlReq.U_Format() ) dm

        dm.Format ( itt_me.fromPrim 99u ) defaultCommandSource
        |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 1, cnt )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            let r4 = GetCounterValue i dm
            Assert.StrictEqual( 1, r4 )

    [<Fact>]
    member _.Format_004() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Format<- ( fun itt src ->
            cnt <- cnt + 1
            Task.FromResult ()
        )

        // Add delay action
        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_Delay( 1000 );
        })

        let startTime = Environment.TickCount64
        dm.Format ( itt_me.fromPrim 99u ) defaultCommandSource
        |> Functions.RunTaskSynchronously
        let endTime = Environment.TickCount64
        Assert.True(( endTime - startTime >= 1000 ))

        Assert.StrictEqual( 1, cnt )

    [<Fact>]
    member _.NotifyLUReset_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_NotifyLUReset <- ( fun itt src ->
            cnt <- cnt + 1
        )

        AddCounterAction 1 ( MediaCtrlReq.U_Format() ) dm

        dm.NotifyLUReset ValueNone ValueNone
        Assert.StrictEqual( 1, cnt )

        let r4 = GetCounterValue 1 dm
        Assert.StrictEqual( 0, r4 )

    [<Fact>]
    member _.MediaControl_GetAllTraps_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        let r1 = GetAllTraps dm
        Assert.Empty r1


    [<Fact>]
    member _.MediaControl_GetAllTraps_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 1 ( MediaCtrlReq.U_Format() ) dm

        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )
        Assert.True r1.[0].Event.IsU_Format
        match r1.[0].Action with
        | MediaCtrlRes.U_Count( z ) ->
            Assert.StrictEqual( 1, z.Index )
            Assert.StrictEqual( 0, z.Value )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_GetAllTraps_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            AddCounterAction i ( MediaCtrlReq.U_Format() ) dm

        let r1 = GetAllTraps dm
        Assert.StrictEqual( Constants.DEBUG_MEDIA_MAX_TRAP_COUNT, r1.Length )

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            Assert.True r1.[ i - 1 ].Event.IsU_Format
            match r1.[ i - 1 ].Action with
            | MediaCtrlRes.U_Count( z ) ->
                Assert.StrictEqual( i, z.Index )
                Assert.StrictEqual( 0, z.Value )
            | _ ->
                Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_GetAllTraps_Event_TestUnitReady() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 1 ( MediaCtrlReq.U_TestUnitReady() ) dm
            
        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )
        Assert.True r2.[0].Event.IsU_TestUnitReady

    [<Fact>]
    member _.MediaControl_GetAllTraps_Event_ReadCapacity() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 1 ( MediaCtrlReq.U_ReadCapacity() ) dm

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )
        Assert.True r2.[0].Event.IsU_ReadCapacity

    [<Fact>]
    member _.MediaControl_GetAllTraps_Event_Read() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 1 ( MediaCtrlReq.U_Read({ StartLBA = 0UL; EndLBA = 1UL; }) ) dm

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )

        match r2.[0].Event with
        | MediaCtrlRes.U_Read( z ) ->
            Assert.StrictEqual( 0UL, z.StartLBA )
            Assert.StrictEqual( 1UL, z.EndLBA )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_GetAllTraps_Event_Write() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 1 ( MediaCtrlReq.U_Write({ StartLBA = 0UL; EndLBA = 1UL; }) ) dm

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )
        match r2.[0].Event with
        | MediaCtrlRes.U_Write( z ) ->
            Assert.StrictEqual( 0UL, z.StartLBA )
            Assert.StrictEqual( 1UL, z.EndLBA )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_GetAllTraps_Event_Format() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 1 ( MediaCtrlReq.U_Format() ) dm

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )
        Assert.True r2.[0].Event.IsU_Format

    [<Fact>]
    member _.MediaControl_GetAllTraps_Action_ACA() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_ACA( "zzzzzz" );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )
        match r2.[0].Action with
        | MediaCtrlRes.U_ACA( z ) ->
            Assert.StrictEqual( "zzzzzz", z )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_GetAllTraps_Action_LUReset() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_LUReset( "yyyyy" );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )
        match r2.[0].Action with
        | MediaCtrlRes.U_LUReset( z ) ->
            Assert.StrictEqual( "yyyyy", z )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_GetAllTraps_Action_Count() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 5 ( MediaCtrlReq.U_Format() ) dm

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )
        match r2.[0].Action with
        | MediaCtrlRes.U_Count( z ) ->
            Assert.StrictEqual( 5, z.Index )
            Assert.StrictEqual( 0, z.Value )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_GetAllTraps_Action_Delay() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_Delay( 99 );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )
        match r2.[0].Action with
        | MediaCtrlRes.U_Delay( z ) ->
            Assert.StrictEqual( 99, z )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_AddTrap_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        for i = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            AddCounterAction i ( MediaCtrlReq.U_Format() ) dm

        let r1 =
            SendMediaCtrl dm (
                MediaCtrlReq.U_AddTrap({
                    Event = MediaCtrlReq.U_Format();
                    Action = MediaCtrlReq.U_Count( 1 );
                })
            )
        match r1 with
        | MediaCtrlRes.U_AddTrapResult( y ) ->
            Assert.False y.Result
            Assert.StartsWith( "The number of registered traps has exceeded the limit", y.ErrorMessage )
        | _ ->
            Assert.Fail __LINE__

        let r2 = GetAllTraps dm
        Assert.StrictEqual( Constants.DEBUG_MEDIA_MAX_TRAP_COUNT, r2.Length )

    [<Fact>]
    member _.MediaControl_AddTrap_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddTrap dm ({
            Event = MediaCtrlReq.U_Read({
                StartLBA = 1UL;
                EndLBA = 2UL;
            });
            Action = MediaCtrlReq.U_Count( 1 );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )

        match r2.[0].Event with
        | MediaCtrlRes.U_Read( x ) ->
            Assert.StrictEqual( 1UL, x.StartLBA )
            Assert.StrictEqual( 2UL, x.EndLBA )
        | _ ->
            Assert.Fail __LINE__

        match r2.[0].Action with
        | MediaCtrlRes.U_Count( x ) ->
            Assert.StrictEqual( 1, x.Index )
            Assert.StrictEqual( 0, x.Value )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_AddTrap_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddTrap dm ({
            Event = MediaCtrlReq.U_Read({
                StartLBA = 1UL;
                EndLBA = 1UL;
            });
            Action = MediaCtrlReq.U_Count( 1 );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )

        match r2.[0].Event with
        | MediaCtrlRes.U_Read( x ) ->
            Assert.StrictEqual( 1UL, x.StartLBA )
            Assert.StrictEqual( 1UL, x.EndLBA )
        | _ ->
            Assert.Fail __LINE__

        match r2.[0].Action with
        | MediaCtrlRes.U_Count( x ) ->
            Assert.StrictEqual( 1, x.Index )
            Assert.StrictEqual( 0, x.Value )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_AddTrap_004() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        let r1 =
            SendMediaCtrl dm (
                MediaCtrlReq.U_AddTrap({
                    Event = MediaCtrlReq.U_Read({
                        StartLBA = 2UL;
                        EndLBA = 1UL;
                    });
                    Action = MediaCtrlReq.U_Count( 1 );
                })
            )
        match r1 with
        | MediaCtrlRes.U_AddTrapResult( y ) ->
            Assert.False y.Result
            Assert.StartsWith( "Invalid value", y.ErrorMessage )
        | _ ->
            Assert.Fail __LINE__

        let r2 = GetAllTraps dm
        Assert.Empty r2

    [<Fact>]
    member _.MediaControl_AddTrap_005() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddTrap dm ({
            Event = MediaCtrlReq.U_Write({
                StartLBA = 1UL;
                EndLBA = 2UL;
            });
            Action = MediaCtrlReq.U_Count( 1 );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )

        match r2.[0].Event with
        | MediaCtrlRes.U_Write( x ) ->
            Assert.StrictEqual( 1UL, x.StartLBA )
            Assert.StrictEqual( 2UL, x.EndLBA )
        | _ ->
            Assert.Fail __LINE__

        match r2.[0].Action with
        | MediaCtrlRes.U_Count( x ) ->
            Assert.StrictEqual( 1, x.Index )
            Assert.StrictEqual( 0, x.Value )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_AddTrap_006() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddTrap dm ({
            Event = MediaCtrlReq.U_Write({
                StartLBA = 1UL;
                EndLBA = 1UL;
            });
            Action = MediaCtrlReq.U_Count( 1 );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )

        match r2.[0].Event with
        | MediaCtrlRes.U_Write( x ) ->
            Assert.StrictEqual( 1UL, x.StartLBA )
            Assert.StrictEqual( 1UL, x.EndLBA )
        | _ ->
            Assert.Fail __LINE__

        match r2.[0].Action with
        | MediaCtrlRes.U_Count( x ) ->
            Assert.StrictEqual( 1, x.Index )
            Assert.StrictEqual( 0, x.Value )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_AddTrap_007() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        let r1 =
            SendMediaCtrl dm (
                MediaCtrlReq.U_AddTrap({
                    Event = MediaCtrlReq.U_Write({
                        StartLBA = 2UL;
                        EndLBA = 1UL;
                    });
                    Action = MediaCtrlReq.U_Count( 1 );
                })
            )
        match r1 with
        | MediaCtrlRes.U_AddTrapResult( y ) ->
            Assert.False y.Result
            Assert.StartsWith( "Invalid value", y.ErrorMessage )
        | _ ->
            Assert.Fail __LINE__

        let r2 = GetAllTraps dm
        Assert.Empty r2

    [<Fact>]
    member _.MediaControl_AddTrap_008() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_Count( 1 );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )

        match r2.[0].Event with
        | MediaCtrlRes.U_Format() ->
            ()
        | _ ->
            Assert.Fail __LINE__

        match r2.[0].Action with
        | MediaCtrlRes.U_Count( x ) ->
            Assert.StrictEqual( 1, x.Index )
            Assert.StrictEqual( 0, x.Value )
        | _ ->
            Assert.Fail __LINE__

        Assert.StrictEqual( 0, GetCounterValue 1 dm )

    [<Fact>]
    member _.MediaControl_AddTrap_009() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_ACA( "aaa" );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )

        match r2.[0].Event with
        | MediaCtrlRes.U_Format() ->
            ()
        | _ ->
            Assert.Fail __LINE__

        match r2.[0].Action with
        | MediaCtrlRes.U_ACA( x ) ->
            Assert.StrictEqual( "aaa", x )
        | _ ->
            Assert.Fail __LINE__

        Assert.StrictEqual( -1, GetCounterValue 1 dm )

    [<Fact>]
    member _.MediaControl_ClearTraps_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        let r1 = GetAllTraps dm
        Assert.Empty r1

        let r2 = SendMediaCtrl dm ( MediaCtrlReq.U_ClearTraps() )
        match r2 with
        | MediaCtrlRes.U_ClearTrapsResult( y ) ->
            Assert.True y.Result
            Assert.StrictEqual( "", y.ErrorMessage )
        | _ ->
            Assert.Fail __LINE__

        let r2 = GetAllTraps dm
        Assert.Empty r2

    [<Fact>]
    member _.MediaControl_ClearTraps_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 1 ( MediaCtrlReq.U_Format() ) dm

        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        Assert.StrictEqual( 0, GetCounterValue 1 dm )

        let r2 = SendMediaCtrl dm ( MediaCtrlReq.U_ClearTraps() )
        match r2 with
        | MediaCtrlRes.U_ClearTrapsResult( y ) ->
            Assert.True y.Result
            Assert.StrictEqual( "", y.ErrorMessage )
        | _ ->
            Assert.Fail __LINE__

        let r2 = GetAllTraps dm
        Assert.Empty r2
        Assert.StrictEqual( -1, GetCounterValue 1 dm )

    [<Fact>]
    member _.MediaControl_ClearTraps_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        for _ = 1 to Constants.DEBUG_MEDIA_MAX_TRAP_COUNT do
            AddCounterAction 1 ( MediaCtrlReq.U_Format() ) dm

        let r1 = GetAllTraps dm
        Assert.StrictEqual( Constants.DEBUG_MEDIA_MAX_TRAP_COUNT, r1.Length )

        let r2 = SendMediaCtrl dm ( MediaCtrlReq.U_ClearTraps() )
        match r2 with
        | MediaCtrlRes.U_ClearTrapsResult( y ) ->
            Assert.True y.Result
            Assert.StrictEqual( "", y.ErrorMessage )
        | _ ->
            Assert.Fail __LINE__

        let r3 = GetAllTraps dm
        Assert.Empty r3

    [<Fact>]
    member _.MediaControl_GetCounterValue_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        let r1 = GetAllTraps dm
        Assert.Empty r1

        let r2 = SendMediaCtrl dm ( MediaCtrlReq.U_GetCounterValue( 99 ) )
        match r2 with
        | MediaCtrlRes.U_CounterValue( y ) ->
            Assert.StrictEqual( -1, y )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_GetCounterValue_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 98 ( MediaCtrlReq.U_TestUnitReady() ) dm

        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 = SendMediaCtrl dm ( MediaCtrlReq.U_GetCounterValue( 99 ) )
        match r2 with
        | MediaCtrlRes.U_CounterValue( y ) ->
            Assert.StrictEqual( -1, y )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_GetCounterValue_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        AddCounterAction 88 ( MediaCtrlReq.U_TestUnitReady() ) dm

        let r1 = GetAllTraps dm
        Assert.StrictEqual( 1, r1.Length )

        let r2 = SendMediaCtrl dm ( MediaCtrlReq.U_GetCounterValue( 88 ) )
        match r2 with
        | MediaCtrlRes.U_CounterValue( y ) ->
            Assert.StrictEqual( 0, y )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_ACA_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Format<- ( fun itt src -> task {
            cnt <- cnt + 1
        })

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_ACA( "abc" );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )

        try
            dm.Format ( itt_me.fromPrim 99u ) defaultCommandSource
            |> Functions.RunTaskSynchronously
        with
        | :? SCSIACAException as x ->
            Assert.StrictEqual( "abc", x.Message )
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.MediaControl_LUReset_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        let mutable cnt = 0
        stub_media.p_Format<- ( fun itt src -> task {
            cnt <- cnt + 1
        })

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_LUReset( "abc" );
        })

        let r2 = GetAllTraps dm
        Assert.StrictEqual( 1, r2.Length )

        try
            dm.Format ( itt_me.fromPrim 99u ) defaultCommandSource
            |> Functions.RunTaskSynchronously
        with
        | :? SCSIACAException as x ->
            Assert.Fail __LINE__
        | _ as x ->
            Assert.StrictEqual( "abc", x.Message )

    [<Fact>]
    member _.MediaControl_GetTaskWaitStatus_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

        let resp = GetTaskWaitStatus dm
        Assert.Empty resp

    [<Fact>]
    member _.MediaControl_GetTaskWaitStatus_002() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        stub_media.p_Format <- ( fun _ _ -> Task.FromResult () )

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_Wait()
        })

        let resp2 = SendMediaCtrl dm (
            MediaCtrlReq.U_Resume({
                TSIH = tsih_me.fromPrim 1us;
                ITT = itt_me.fromPrim 2u
            })
        )
        match resp2 with
        | MediaCtrlRes.U_ResumeResult( y ) ->
            Assert.False y.Result
            Assert.StrictEqual( "Specified task with TSIH does not exist.", y.ErrorMessage )
        | _ ->
            Assert.Fail __LINE__

        let resp3 = GetTaskWaitStatus dm
        Assert.Empty resp3

    [<Fact>]
    member _.MediaControl_GetTaskWaitStatus_003() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        stub_media.p_Format <- ( fun _ _ -> Task.FromResult () )

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_Wait()
        })

        [|
            fun () -> task {
                do! dm.Format ( itt_me.fromPrim 1u ) defaultCommandSource
            };
            fun () -> task {
                while ( GetTaskWaitStatus dm ).Length <= 0 do
                    do! Task.Delay 10
                let resp3 = GetTaskWaitStatus dm
                Assert.StrictEqual( 1, resp3.Length )
                Assert.StrictEqual( tsih_me.fromPrim 0us, resp3.[0].TSIH )
                Assert.StrictEqual( itt_me.fromPrim 1u, resp3.[0].ITT )
                Assert.StrictEqual( "Format", resp3.[0].Description )

                let resp2 = SendMediaCtrl dm (
                    MediaCtrlReq.U_Resume({
                        TSIH = tsih_me.fromPrim 1us;    // TSIH missing
                        ITT = itt_me.fromPrim 1u
                    })
                )
                match resp2 with
                | MediaCtrlRes.U_ResumeResult( y ) ->
                    Assert.False y.Result
                    Assert.StrictEqual( "Specified task with TSIH does not exist.", y.ErrorMessage )
                | _ ->
                    Assert.Fail __LINE__

                let resp3 = SendMediaCtrl dm (
                    MediaCtrlReq.U_Resume({
                        TSIH = tsih_me.fromPrim 0us;
                        ITT = itt_me.fromPrim 1u
                    })
                )
                match resp3 with
                | MediaCtrlRes.U_ResumeResult( y ) ->
                    Assert.True y.Result
                    Assert.StrictEqual( "", y.ErrorMessage )
                | _ ->
                    Assert.Fail __LINE__
            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore

    [<Fact>]
    member _.MediaControl_GetTaskWaitStatus_004() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        stub_media.p_Format <- ( fun _ _ -> Task.FromResult () )

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_Wait()
        })

        [|
            fun () -> task {
                do! dm.Format ( itt_me.fromPrim 1u ) defaultCommandSource
            };
            fun () -> task {
                while ( GetTaskWaitStatus dm ).Length <= 0 do
                    do! Task.Delay 10
                let resp3 = GetTaskWaitStatus dm
                Assert.StrictEqual( 1, resp3.Length )
                Assert.StrictEqual( tsih_me.fromPrim 0us, resp3.[0].TSIH )
                Assert.StrictEqual( itt_me.fromPrim 1u, resp3.[0].ITT )
                Assert.StrictEqual( "Format", resp3.[0].Description )

                let resp2 = SendMediaCtrl dm (
                    MediaCtrlReq.U_Resume({
                        TSIH = tsih_me.fromPrim 0us;
                        ITT = itt_me.fromPrim 2u    // ITT missing
                    })
                )
                match resp2 with
                | MediaCtrlRes.U_ResumeResult( y ) ->
                    Assert.False y.Result
                    Assert.StrictEqual( "Specified task with ITT does not exist.", y.ErrorMessage )
                | _ ->
                    Assert.Fail __LINE__

                let resp3 = SendMediaCtrl dm (
                    MediaCtrlReq.U_Resume({
                        TSIH = tsih_me.fromPrim 0us;
                        ITT = itt_me.fromPrim 1u
                    })
                )
                match resp3 with
                | MediaCtrlRes.U_ResumeResult( y ) ->
                    Assert.True y.Result
                    Assert.StrictEqual( "", y.ErrorMessage )
                | _ ->
                    Assert.Fail __LINE__

            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore

    [<Fact>]
    member _.MediaControl_GetTaskWaitStatus_005() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        stub_media.p_Format <- ( fun _ _ -> Task.FromResult () )

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_Wait()
        })

        [|
            fun () -> task {
                do! dm.Format ( itt_me.fromPrim 1u ) defaultCommandSource

                let resp5 = GetTaskWaitStatus dm
                Assert.Empty resp5
            };
            fun () -> task {
                while ( GetTaskWaitStatus dm ).Length <= 0 do
                    do! Task.Delay 10
                let resp3 = GetTaskWaitStatus dm
                Assert.StrictEqual( 1, resp3.Length )
                Assert.StrictEqual( tsih_me.fromPrim 0us, resp3.[0].TSIH )
                Assert.StrictEqual( itt_me.fromPrim 1u, resp3.[0].ITT )
                Assert.StrictEqual( "Format", resp3.[0].Description )

                let resp2 = SendMediaCtrl dm (
                    MediaCtrlReq.U_Resume({
                        TSIH = tsih_me.fromPrim 0us;
                        ITT = itt_me.fromPrim 1u
                    })
                )
                match resp2 with
                | MediaCtrlRes.U_ResumeResult( y ) ->
                    Assert.True y.Result
                    Assert.StrictEqual( "", y.ErrorMessage )
                | _ ->
                    Assert.Fail __LINE__

                while ( GetTaskWaitStatus dm ).Length > 0 do
                    do! Task.Delay 10

                let resp4 = GetTaskWaitStatus dm
                Assert.Empty resp4
            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore

    [<Fact>]
    member _.MediaControl_GetTaskWaitStatus_006() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        stub_media.p_Format <- ( fun _ _ -> Task.FromResult () )

        AddTrap dm ({
            Event = MediaCtrlReq.U_Format();
            Action = MediaCtrlReq.U_Wait()
        })

        [|
            for i = 1 to Constants.DEBUG_MEDIA_MAX_TASK_WAIT_STATUS do
                fun () -> task {
                    do! dm.Format ( itt_me.fromPrim ( uint32 i ) ) defaultCommandSource
                };
            fun () -> task {
                while ( GetTaskWaitStatus dm ).Length < Constants.DEBUG_MEDIA_MAX_TASK_WAIT_STATUS do
                    do! Task.Delay 10
                let resp3 = GetTaskWaitStatus dm
                Assert.StrictEqual( Constants.DEBUG_MEDIA_MAX_TASK_WAIT_STATUS, resp3.Length )

                let resp4 = SendMediaCtrl dm ( MediaCtrlReq.U_ClearTraps() )
                match resp4 with
                | MediaCtrlRes.U_ClearTrapsResult( y ) ->
                    Assert.True y.Result
                    Assert.StrictEqual( "", y.ErrorMessage )
                | _ ->
                    Assert.Fail __LINE__

                let resp5 = GetTaskWaitStatus dm
                Assert.StrictEqual( Constants.DEBUG_MEDIA_MAX_TASK_WAIT_STATUS, resp5.Length )

                for i = 1 to Constants.DEBUG_MEDIA_MAX_TASK_WAIT_STATUS do
                    let resp2 = SendMediaCtrl dm (
                        MediaCtrlReq.U_Resume({
                            TSIH = tsih_me.fromPrim 0us;
                            ITT = itt_me.fromPrim ( uint32 i );
                        })
                    )
                    match resp2 with
                    | MediaCtrlRes.U_ResumeResult( y ) ->
                        Assert.True y.Result
                        Assert.StrictEqual( "", y.ErrorMessage )
                    | _ ->
                        Assert.Fail __LINE__

                while ( GetTaskWaitStatus dm ).Length > 0 do
                    do! Task.Delay 10

                let resp4 = GetTaskWaitStatus dm
                Assert.Empty resp4
            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore

    [<Fact>]
    member _.MediaControl_Unexpected_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let stub_media = new CMedia_Stub( p_GetBlockSize = fun _ -> Blocksize.BS_512 )
        stat_stub.p_CreateMedia <- ( fun c lun m k -> stub_media )
        let dm = new DebugMedia( stat_stub, defaultConf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
        stub_media.p_Format <- ( fun _ _ -> Task.FromResult () )

        task {
            let! r1 = dm.MediaControl( MediaCtrlReq.U_VHDX( MediaCtrlReq.U_VhdxTakeSnapshot( "" ) ) )
            match r1 with
            | MediaCtrlRes.U_Unexpected( y ) ->
                Assert.StartsWith( "Unexpected media control request was received", y )
            | _ ->
                Assert.Fail __LINE__
        }

