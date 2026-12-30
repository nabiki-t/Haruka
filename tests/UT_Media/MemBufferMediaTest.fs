//=============================================================================
// Haruka Software Storage.
// MemBufferMediaTest.fs : Test cases for MemBufferMedia class.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.Media

//=============================================================================
// Import declaration

open System

open Xunit

open Haruka.Constants
open Haruka.Commons
open Haruka.Test
open Haruka.Media
open Haruka.IODataTypes

//=============================================================================
// Class implementation

type MemBufferMedia_Test () =

    ///////////////////////////////////////////////////////////////////////////
    // Common definition

    let wCmdSrc ( k1 : IKiller ) : CommandSourceInfo =
        {
            I_TNexus = new ITNexus( "Initiator", isid_me.zero, "Target", tpgt_me.zero )
            CID = cid_me.zero;
            ConCounter = concnt_me.zero;
            TSIH = tsih_me.zero;
            ProtocolService = new CProtocolService_Stub() :> IProtocolService
            SessionKiller = k1
        }

    let fillBuffer ( b : byte[] ) =
        let r = new Random()
        r.NextBytes b
        b

    do
        let lock = GlbFunc.LogParamUpdateLock()
        HLogger.SetLogParameters( 100u, 100u, 0u, LogLevel.LOGLEVEL_OFF, stderr )
        lock.ReleaseMutex() |> ignore
        
    ///////////////////////////////////////////////////////////////////////////
    // Test cases

    [<Fact>]
    member _.Constructor_001() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 0UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller

        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        Assert.StrictEqual( 2048UL, mb.BufferLineSize )
        Assert.StrictEqual( blkcnt_me.zero64, ( mb :> IMedia ).BlockCount )

    [<Fact>]
    member _.Constructor_002() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            BytesCount = 512UL - 1UL;
            MediaName = "";
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        Assert.StrictEqual( blkcnt_me.zero64, ( mb :> IMedia ).BlockCount )
        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.Empty m_Buffer

    [<Fact>]
    member _.Constructor_003() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        Assert.StrictEqual( blkcnt_me.ofUInt64 1UL, ( mb :> IMedia ).BlockCount )
        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 1, m_Buffer.Length )

    [<Fact>]
    member _.Constructor_004() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        Assert.StrictEqual( blkcnt_me.ofUInt64 4UL, ( mb :> IMedia ).BlockCount )
        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 1, m_Buffer.Length )

    [<Fact>]
    member _.Constructor_005() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL + 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        Assert.StrictEqual( blkcnt_me.ofUInt64 5UL, ( mb :> IMedia ).BlockCount )
        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 2, m_Buffer.Length )

    [<Fact>]
    member _.Constructor_006() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * ( uint64 Array.MaxLength );
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        Assert.StrictEqual( 4UL * ( uint64 Array.MaxLength ) |> blkcnt_me.ofUInt64, ( mb :> IMedia ).BlockCount )
        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( Array.MaxLength, m_Buffer.Length )

    [<Fact>]
    member _.Constructor_007() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * ( uint64 Array.MaxLength ) + 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        Assert.StrictEqual( 4UL * ( uint64 Array.MaxLength ) |> blkcnt_me.ofUInt64, ( mb :> IMedia ).BlockCount )
        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( Array.MaxLength, m_Buffer.Length )

    [<Fact>]
    member _.Terminate_001() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 2, m_Buffer.Length )
        ( mb :> IMedia ).Initialize()

        Assert.NotNull m_Buffer.[0]
        Assert.NotNull m_Buffer.[1]

        ( mb :> IMedia ).Terminate()

        Assert.Null m_Buffer.[0]
        Assert.Null m_Buffer.[1]

    [<Fact>]
    member _.Initialize_001() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 2, m_Buffer.Length )
        Assert.Null m_Buffer.[0]
        Assert.Null m_Buffer.[1]

        ( mb :> IMedia ).Initialize()

        Assert.NotNull m_Buffer.[0]
        Assert.NotNull m_Buffer.[1]

    [<Fact>]
    member _.Closing_001() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 2, m_Buffer.Length )
        ( mb :> IMedia ).Initialize()

        Assert.NotNull m_Buffer.[0]
        Assert.NotNull m_Buffer.[1]

        ( mb :> IMedia ).Closing()

        Assert.Null m_Buffer.[0]
        Assert.Null m_Buffer.[1]

    [<Fact>]
    member _.ReadCapacity_001() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        let r = ( mb :> IMedia ).ReadCapacity( itt_me.fromPrim 0u ) ( wCmdSrc k1 )
        Assert.StrictEqual( blkcnt_me.ofUInt64 4UL, r )

    [<Fact>]
    member _.TestUnitReady_001() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        Assert.StrictEqual( ValueNone, ( mb :> IMedia ).TestUnitReady ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) )

    [<Fact>]
    member _.Read_001() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte > 512
        let wr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 512, wr )

    [<Fact>]
    member _.Read_002() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte > 513
        try
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? SCSIACAException as x ->
            Assert.StartsWith( "Out of media capacity", x.Message )

    [<Fact>]
    member _.Read_003() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 0 )
        let wr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) ( blkcnt_me.ofUInt64 10UL ) ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 0, wr )

    [<Fact>]
    member _.Read_004() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 1 )
        try
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) ( blkcnt_me.ofUInt64 10UL ) ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? SCSIACAException as x ->
            Assert.StartsWith( "Out of media capacity", x.Message )

    [<Fact>]
    member _.Read_005() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 0 )
        try
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) ( blkcnt_me.ofUInt64 11UL ) ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? SCSIACAException as x ->
            Assert.StartsWith( "Out of media capacity", x.Message )

    [<Fact>]
    member _.Read_006() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte > 5120
        let wr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 5120, wr )

    [<Fact>]
    member _.Read_007() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 512 * 10 + 1 )
        try
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? SCSIACAException as x ->
            Assert.StartsWith( "Out of media capacity", x.Message )

    [<Fact>]
    member _.Read_008() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let rbuf = Array.zeroCreate< byte >( 4 * 512 - 1 )
        let rr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment rbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( rr, rbuf.Length )
        Assert.True(( GlbFunc.Compare wbuf 0 rbuf 0 rbuf.Length ))

    [<Fact>]
    member _.Read_009() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let rbuf = Array.zeroCreate< byte >( 4 * 512 )
        let rr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment rbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( rr, rbuf.Length )
        Assert.True(( GlbFunc.Compare wbuf 0 rbuf 0 rbuf.Length ))

    [<Fact>]
    member _.Read_010() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let rbuf = Array.zeroCreate< byte >( 4 * 512 + 1 )
        let rr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment rbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( rr, rbuf.Length )
        Assert.True(( GlbFunc.Compare wbuf 0 rbuf 0 rbuf.Length ))

    [<Fact>]
    member _.Read_011() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 3 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let rbuf = Array.zeroCreate< byte >( 4 * 512 * 2 - 1 )
        let rr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment rbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( rr, rbuf.Length )
        Assert.True(( GlbFunc.Compare wbuf 0 rbuf 0 rbuf.Length ))

    [<Fact>]
    member _.Read_012() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 3 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let rbuf = Array.zeroCreate< byte >( 4 * 512 * 2 )
        let rr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment rbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( rr, rbuf.Length )
        Assert.True(( GlbFunc.Compare wbuf 0 rbuf 0 rbuf.Length ))

    [<Fact>]
    member _.Read_013() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 3 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let rbuf = Array.zeroCreate< byte >( 4 * 512 * 2 + 1 )
        let rr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 ( ArraySegment rbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( rr, rbuf.Length )
        Assert.True(( GlbFunc.Compare wbuf 0 rbuf 0 rbuf.Length ))

    [<Fact>]
    member _.Read_014() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 3 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let rbuf = Array.zeroCreate< byte >( 4 * 512 * 2 )
        let rr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.one64 ( ArraySegment rbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( rr, rbuf.Length )
        Assert.True(( GlbFunc.Compare wbuf 512 rbuf 0 rbuf.Length ))

    [<Fact>]
    member _.Read_015() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 3 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let rbuf = Array.zeroCreate< byte >( 4 * 512 * 2 )
        let rr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) ( blkcnt_me.ofUInt64 4UL ) ( ArraySegment rbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( rr, rbuf.Length )
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 ) rbuf 0 rbuf.Length ))

    [<Fact>]
    member _.Read_016() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 3 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let rbuf = Array.zeroCreate< byte >( 4 * 512 * 2 )
        let rr =
            ( mb :> IMedia ).Read ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.one64 ( ArraySegment( rbuf, 10, rbuf.Length - 10 ) )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( rr, rbuf.Length - 10 )
        Assert.True(( GlbFunc.Compare wbuf 512 rbuf 10 ( rbuf.Length - 10 ) ))

    [<Fact>]
    member _.Write_001() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte > 512
        let wr =
            ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 512, wr )

    [<Fact>]
    member _.Write_002() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte > 513
        try
            ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? SCSIACAException as x ->
            Assert.StartsWith( "Out of media capacity", x.Message )

    [<Fact>]
    member _.Write_003() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte > 512
        try
            ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 1UL ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? SCSIACAException as x ->
            Assert.StartsWith( "Out of media capacity", x.Message )

    [<Fact>]
    member _.Write_004() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 0 )
        let wr =
            ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) ( blkcnt_me.ofUInt64 10UL ) 0UL ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 0, wr )

    [<Fact>]
    member _.Write_005() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 1 )
        try
            ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) ( blkcnt_me.ofUInt64 10UL ) 0UL ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? SCSIACAException as x ->
            Assert.StartsWith( "Out of media capacity", x.Message )

    [<Fact>]
    member _.Write_006() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 0 )
        try
            ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) ( blkcnt_me.ofUInt64 11UL ) 0UL ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? SCSIACAException as x ->
            Assert.StartsWith( "Out of media capacity", x.Message )

    [<Fact>]
    member _.Write_007() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte > 5120
        let wr =
            ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
        Assert.StrictEqual( 5120, wr )

    [<Fact>]
    member _.Write_008() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 512UL * 10UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 512 * 10 + 1 )
        try
            ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? SCSIACAException as x ->
            Assert.StartsWith( "Out of media capacity", x.Message )

    [<Fact>]
    member _.Write_009() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 - 1 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 2, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 0 m_Buffer.[0] 0 wbuf.Length ))

    [<Fact>]
    member _.Write_010() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 2, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 0 m_Buffer.[0] 0 wbuf.Length ))

    [<Fact>]
    member _.Write_011() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 + 1 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 2, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 0 m_Buffer.[0] 0 ( 4 * 512 ) ))
        Assert.StrictEqual( wbuf.[ 4 * 512 ], m_Buffer.[1][0] )

    [<Fact>]
    member _.Write_012() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 - 1 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 3, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 0 m_Buffer.[0] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 ) m_Buffer.[1] 0 ( 4 * 512 - 1 ) ))

    [<Fact>]
    member _.Write_013() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 3, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 0 m_Buffer.[0] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 ) m_Buffer.[1] 0 ( 4 * 512 ) ))

    [<Fact>]
    member _.Write_014() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 + 1 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 3, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 0 m_Buffer.[0] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 ) m_Buffer.[1] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 * 2 ) m_Buffer.[2] 0 1 ))

    [<Fact>]
    member _.Write_015() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.one64 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 3, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 0 m_Buffer.[0] 512 ( 4 * 512 - 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 - 512 ) m_Buffer.[1] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 * 2 - 512 ) m_Buffer.[2] 0 512 ))

    [<Fact>]
    member _.Write_016() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 7UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 3, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 0 m_Buffer.[0] 7 ( 4 * 512 - 7 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 - 7 ) m_Buffer.[1] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 * 2 - 7 ) m_Buffer.[2] 0 7 ))

    [<Fact>]
    member _.Write_017() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) ( blkcnt_me.ofUInt64 4UL ) 0UL ( ArraySegment wbuf )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 3, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 0 m_Buffer.[1] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 4 * 512 ) m_Buffer.[2] 0 ( 4 * 512 ) ))

    [<Fact>]
    member _.Write_018() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf = Array.zeroCreate< byte >( 4 * 512 * 2 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.one64 1UL ( ArraySegment( wbuf, 10, wbuf.Length - 10 ) )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 3, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf 10 m_Buffer.[0] 513 ( 4 * 512 - 513 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 10 + 4 * 512 - 513 ) m_Buffer.[1] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf ( 10 + 4 * 512 * 2 - 513 ) m_Buffer.[2] 0 7 ))

    [<Fact>]
    member _.Write_019() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 3UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller()
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let wbuf1 = Array.zeroCreate< byte >( 4 * 512 * 3 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) blkcnt_me.zero64 0UL ( ArraySegment wbuf1 )
        |> Functions.RunTaskSynchronously
        |> ignore

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 3, m_Buffer.Length )

        Assert.True(( GlbFunc.Compare wbuf1 0 m_Buffer.[0] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf1 ( 4 * 512 ) m_Buffer.[1] 0 ( 4 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf1 ( 4 * 512 * 2 ) m_Buffer.[2] 0 ( 4 * 512 ) ))

        let wbuf2 = Array.zeroCreate< byte >( 4 * 512 ) |> fillBuffer
        ( mb :> IMedia ).Write ( itt_me.fromPrim 0u ) ( wCmdSrc k1 ) ( blkcnt_me.ofUInt64 2UL ) 0UL ( ArraySegment wbuf2 )
        |> Functions.RunTaskSynchronously
        |> ignore

        Assert.True(( GlbFunc.Compare wbuf2 0 m_Buffer.[0] ( 2 * 512 ) ( 2 * 512 ) ))
        Assert.True(( GlbFunc.Compare wbuf2 ( 2 * 512 ) m_Buffer.[1] 0 ( 2 * 512 ) ))

    [<Fact>]
    member _.Format_001() =
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL )
        ( mb :> IMedia ).Initialize()

        let pr = new PrivateCaller( mb )
        let m_Buffer = pr.GetField( "m_Buffer" ) :?> byte[][]
        Assert.StrictEqual( 2, m_Buffer.Length )
        Assert.NotNull m_Buffer.[0]
        Assert.NotNull m_Buffer.[1]

        let wb0 = m_Buffer.[0]
        let wb1 = m_Buffer.[1]

        ( mb :> IMedia ).Format ( itt_me.fromPrim 0u ) ( wCmdSrc k1 )
        |> Functions.RunTaskSynchronously
        |> ignore

        Assert.NotNull m_Buffer.[0]
        Assert.NotNull m_Buffer.[1]
        Assert.False(( Functions.IsSame wb0 m_Buffer.[0] ))
        Assert.False(( Functions.IsSame wb1 m_Buffer.[1] ))
        
    [<Fact>]
    member _.MediaControl_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL ) :> IMedia

        let r =
            mb.MediaControl( MediaCtrlReq.U_Debug( MediaCtrlReq.U_GetAllTraps() ) )
            |> Functions.RunTaskSynchronously
        match r with
        | MediaCtrlRes.U_Unexpected( x ) ->
            Assert.StartsWith( "MemBuffer media does not support media controls", x )
        | _ ->
            Assert.Fail __LINE__
        
    [<Fact>]
    member _.GetSubMedia_001() =
        let k1 = new HKiller() :> IKiller
        let stat_stub = new CStatus_Stub()
        let conf : TargetGroupConf.T_MemBuffer = {
            IdentNumber = mediaidx_me.fromPrim 0u;
            MediaName = "";
            BytesCount = 4UL * 512UL * 2UL;
            BlockSize = Blocksize.BS_512;
        }
        let k1 = new HKiller() :> IKiller
        let mb = new MemBufferMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 2048UL ) :> IMedia
        Assert.Empty( mb.GetSubMedia() )

