//=============================================================================
// Haruka Software Storage.
// PlainFileMediaTest.fs : Test cases for PlainFileMedia class.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.Media

//=============================================================================
// Import declaration

open System
open System.IO

open Xunit

open Haruka.Constants
open Haruka.Commons
open Haruka.Test
open Haruka.Media
open Haruka.IODataTypes

//=============================================================================
// Class implementation

type PlainFileMedia_Test () =

    ///////////////////////////////////////////////////////////////////////////
    // Common definition

    let getCmdSource ( k : IKiller ) : CommandSourceInfo = 
        {
            I_TNexus = new ITNexus( "Initiator", isid_me.zero, "Target", tpgt_me.zero )
            CID = cid_me.zero;
            ConCounter = concnt_me.zero;
            TSIH = tsih_me.zero;
            ProtocolService = new CProtocolService_Stub() :> IProtocolService
            SessionKiller = k
        }

    let CreateZeroFile ( fname : string ) ( len : int32 ) =
        use s = File.CreateText( fname )
        s.Write( Array.zeroCreate<char>( len ) )
        s.Close()

    let getDefaultConf ( fname : string ) : TargetGroupConf.T_PlainFile = {
        IdentNumber = mediaidx_me.fromPrim 0u;
        MediaName = "";
        FileName = fname;
        BlockSize = Blocksize.BS_512;
        WriteProtect = false;
    }

    do
        let lock = GlbFunc.LogParamUpdateLock()
        HLogger.SetLogParameters( 100u, 100u, 0u, LogLevel.LOGLEVEL_OFF, stderr )
        lock.ReleaseMutex() |> ignore
 
    ///////////////////////////////////////////////////////////////////////////
    // Test cases

    [<Fact>]
    member _.Constructor_OpenFailed_001() =
        let testfname = Path.GetTempFileName()
        try
            let stat_stub = new CStatus_Stub()
            let conf = getDefaultConf testfname
            let k1 = new HKiller() :> IKiller
            CreateZeroFile testfname 4096

            let ws = new FileStream( testfname, FileMode.Open, FileAccess.ReadWrite, FileShare.None, 1, true )
            Assert.Throws<IOException> ( fun _ ->
                new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) |> ignore
            )
            |> ignore

            ws.Close()
            ws.Dispose()
            k1.NoticeTerminate()
        finally
            GlbFunc.DeleteFile testfname

    [<Fact>]
    member _.Constructor_FileMissing_001() =
        let testfname = Path.GetTempFileName()
        try
            let stat_stub = new CStatus_Stub()
            let conf = getDefaultConf testfname
            let k1 = new HKiller() :> IKiller
            try
                GlbFunc.DeleteFile( testfname )
            with
            | _ -> ()

            Assert.Throws<FileNotFoundException>( fun _ ->
                new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) |> ignore
            )
            |> ignore

            k1.NoticeTerminate()
        finally
            GlbFunc.DeleteFile testfname

    [<Fact>]
    member _.Closing_001() =
        let testfname = Path.GetTempFileName()
        try
            let stat_stub = new CStatus_Stub()
            let conf = getDefaultConf testfname
            let k1 = new HKiller() :> IKiller
            CreateZeroFile testfname 4096

            let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

            f.Closing()

        finally
            GlbFunc.DeleteFile testfname

    [<Fact>]
    member _.TestUnitReady_001() =
        let testfname = Path.GetTempFileName()
        try
            let stat_stub = new CStatus_Stub()
            let conf = getDefaultConf testfname
            let k1 = new HKiller() :> IKiller
            CreateZeroFile testfname 4096

            let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

            let src = getCmdSource k1
            Assert.StrictEqual( ValueNone, f.TestUnitReady ( itt_me.fromPrim 0u ) src )

            k1.NoticeTerminate()
        finally
            GlbFunc.DeleteFile testfname

    [<Fact>]
    member _.ReadCapacity_001() =
        let testfname = Path.GetTempFileName()
        try
            let stat_stub = new CStatus_Stub()
            let conf = getDefaultConf testfname
            let k1 = new HKiller() :> IKiller
            let src = getCmdSource k1
            let wBlockSize = 512
            CreateZeroFile testfname ( wBlockSize * 8 )

            let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
            let blockCnt = f.ReadCapacity ( itt_me.fromPrim 0u ) src  
            Assert.StrictEqual( blkcnt_me.ofUInt64 8UL, blockCnt )

            k1.NoticeTerminate()
        finally
            GlbFunc.DeleteFile( testfname )

    [<Theory>]
    [<InlineData( 9UL, 0 )>]
    [<InlineData( 8UL, 1 )>]
    [<InlineData( 7UL, 2 )>]
    [<InlineData( 0UL, 9 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 2 )>]
    [<InlineData( 0x7FFFFFFFFFFFFFFFUL, 2 )>]
    member _.Read_OutOfRange_001 ( lba : uint64 ) ( cnt : int32 ) =
        task {
            let testfname = Path.GetTempFileName()
            try
                let stat_stub = new CStatus_Stub()
                let conf = getDefaultConf testfname
                let k1 = new HKiller() :> IKiller
                let src = getCmdSource k1
                let wBlockSize = 512
                CreateZeroFile testfname ( wBlockSize * 8 )

                let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
                let! r =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                        let v = Array.zeroCreate<byte>( cnt * wBlockSize )
                        let! _ = f.Read ( itt_me.fromPrim 0u ) src ( blkcnt_me.ofUInt64 lba ) ( ArraySegment v )
                        ()
                    })
                Assert.Contains( "Out of media capacity", r.Message )
                k1.NoticeTerminate()
            finally
                GlbFunc.DeleteFile( testfname )
        }

    [<Theory>]
    [<InlineData( 8UL, 0 )>]
    [<InlineData( 7UL, 1 )>]
    [<InlineData( 0UL, 8 )>]
    member _.Read_Suceed_001 ( lba : uint64 ) ( cnt : int32 ) =
        task {
            let testfname = Path.GetTempFileName()
            try
                let stat_stub = new CStatus_Stub()
                let conf = getDefaultConf testfname
                let k1 = new HKiller() :> IKiller
                let src = getCmdSource k1
                let wrand = new Random()
                let wBlockSize = 512

                let wrotedata = Array.zeroCreate<byte>( wBlockSize * 8 )
                wrand.NextBytes( wrotedata )
                File.WriteAllBytes( testfname, wrotedata )

                let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
                let buf = Array.zeroCreate<byte>( cnt * wBlockSize )
                let! r = f.Read ( itt_me.fromPrim 0u ) src ( blkcnt_me.ofUInt64 lba ) ( ArraySegment buf )
                Assert.True( wrotedata.[ int32 lba * wBlockSize .. ( int32 lba + cnt ) * wBlockSize - 1 ] = buf )
                Assert.StrictEqual( buf.Length, r )

                k1.NoticeTerminate()
            finally
                GlbFunc.DeleteFile( testfname )
        }

    [<Fact>]
    member _.Read_ReadOnly_001 () =
        task {
            let testfname = Path.GetTempFileName()
            try
                let stat_stub = new CStatus_Stub()
                let conf = {
                    getDefaultConf testfname with
                        WriteProtect = true;
                }
                let k1 = new HKiller() :> IKiller
                let src = getCmdSource k1
                let wrand = new Random()
                let wBlockSize = 512

                let wrotedata = Array.zeroCreate<byte>( wBlockSize * 8 )
                wrand.NextBytes( wrotedata )
                File.WriteAllBytes( testfname, wrotedata )
                File.SetAttributes( testfname, FileAttributes.ReadOnly )

                let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
                let buf = Array.zeroCreate<byte>( wBlockSize )
                let! r = f.Read ( itt_me.fromPrim 0u ) src blkcnt_me.zero64 ( ArraySegment buf )
                Assert.True( wrotedata.[ .. wBlockSize - 1 ] = buf )
                Assert.StrictEqual( buf.Length, r )

                k1.NoticeTerminate()
                File.SetAttributes( testfname, FileAttributes.None )
            finally
                GlbFunc.DeleteFile( testfname )
        }
    [<Fact>]
    member _.Read_AfterClose_001 () =
        task {
            let testfname = Path.GetTempFileName()
            try
                let stat_stub = new CStatus_Stub()
                let conf = getDefaultConf testfname
                let k1 = new HKiller() :> IKiller
                let src = getCmdSource k1
                let wrand = new Random()
                let wBlockSize = 512

                let wrotedata = Array.zeroCreate<byte>( wBlockSize * 8 )
                wrand.NextBytes( wrotedata )
                File.WriteAllBytes( testfname, wrotedata )

                let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
                f.Closing()

                let buf = Array.zeroCreate<byte>( wBlockSize )
                let! _ =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                        let! _ = f.Read ( itt_me.fromPrim 0u ) src blkcnt_me.zero64 ( ArraySegment buf )
                        ()
                    })
                k1.NoticeTerminate()
            finally
                GlbFunc.DeleteFile( testfname )
        }

    [<Theory>]
    [<InlineData( 9UL, 0UL, 0 )>]
    [<InlineData( 8UL, 0UL, 1 )>]
    [<InlineData( 7UL, 0UL, 2 )>]
    [<InlineData( 0UL, 0UL, 9 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 0UL, 2 )>]
    [<InlineData( 0x7FFFFFFFFFFFFFFFUL, 0UL, 2 )>]
    [<InlineData( 0UL, 1UL, 8 )>]
    member _.Write_OutOfRange_001 ( lba : uint64 ) ( offset : uint64 ) ( cnt : int32 ) =
        task {
            let testfname = Path.GetTempFileName()
            try
                let stat_stub = new CStatus_Stub()
                let conf = getDefaultConf testfname
                let k1 = new HKiller() :> IKiller
                let src = getCmdSource k1
                let wBlockSize = 512
                CreateZeroFile testfname ( wBlockSize * 8 )

                let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
                let! r =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                        let v = Array.zeroCreate<byte>( cnt * wBlockSize )
                        let! _ = f.Write ( itt_me.fromPrim 0u ) src ( blkcnt_me.ofUInt64 lba ) offset ( ArraySegment v )
                        ()
                    })
                Assert.Contains( "Out of media capacity", r.Message )

                k1.NoticeTerminate()
            finally
                GlbFunc.DeleteFile( testfname )
        }

    [<Theory>]
    [<InlineData( 8UL, 0UL, 0 )>]
    [<InlineData( 7UL, 0UL, 1 )>]
    [<InlineData( 0UL, 0UL, 8 )>]
    [<InlineData( 0UL, 1UL, 7 )>]
    member _.Write_Suceed_001 ( lba : uint64 ) ( offset : uint64 ) ( cnt : int32 ) =
        task {
            let testfname = Path.GetTempFileName()
            try
                let stat_stub = new CStatus_Stub()
                let conf = getDefaultConf testfname
                let k1 = new HKiller() :> IKiller
                let src = getCmdSource k1
                let wBlockSize = 512
                let wrand = new Random()
                CreateZeroFile testfname ( wBlockSize * 8 )

                let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
                let buf = Array.zeroCreate<byte>( cnt * wBlockSize )
                wrand.NextBytes( buf )
                let! r = f.Write ( itt_me.fromPrim 0u ) src ( blkcnt_me.ofUInt64 lba ) offset ( ArraySegment buf )
                Assert.StrictEqual( buf.Length, r )
                f.Closing()

                let compbuf = File.ReadAllBytes testfname
                Assert.True( compbuf.[ int32 lba * wBlockSize + int32 offset .. ( int32 lba + cnt ) * wBlockSize + int32 offset - 1 ] = buf )

                k1.NoticeTerminate()
            finally
                GlbFunc.DeleteFile( testfname )
        }

    [<Fact>]
    member _.Write_AfterClose_001 () =
        task {
            let testfname = Path.GetTempFileName()
            try
                let stat_stub = new CStatus_Stub()
                let conf = getDefaultConf testfname
                let k1 = new HKiller() :> IKiller
                let src = getCmdSource k1
                let wrand = new Random()
                let wBlockSize = 512

                let wrotedata = Array.zeroCreate<byte>( wBlockSize * 8 )
                wrand.NextBytes( wrotedata )
                File.WriteAllBytes( testfname, wrotedata )

                let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
                f.Closing()

                let buf = Array.zeroCreate<byte>( wBlockSize )
                let! _ =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                        let! _ = f.Write ( itt_me.fromPrim 0u ) src blkcnt_me.zero64 0UL ( ArraySegment buf )
                        ()
                    })
                k1.NoticeTerminate()
            finally
                GlbFunc.DeleteFile( testfname )
        }

    [<Fact>]
    member _.Write_ReadOnly_001 () =
        task {
            let testfname = Path.GetTempFileName()
            try
                let stat_stub = new CStatus_Stub()
                let conf = {
                    getDefaultConf testfname with
                        WriteProtect = true;
                }
                let k1 = new HKiller() :> IKiller
                let src = getCmdSource k1
                let wrand = new Random()
                let wBlockSize = 512

                let wrotedata = Array.zeroCreate<byte>( wBlockSize * 8 )
                wrand.NextBytes( wrotedata )
                File.WriteAllBytes( testfname, wrotedata )

                let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
                f.Closing()

                let buf = Array.zeroCreate<byte>( wBlockSize )
                let! _ =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                        let! _ = f.Write ( itt_me.fromPrim 0u ) src blkcnt_me.zero64 0UL ( ArraySegment buf )
                        ()
                    })
                k1.NoticeTerminate()
            finally
                GlbFunc.DeleteFile( testfname )
        }

    [<Fact>]
    member _.Format_001() =
        let testfname = Path.GetTempFileName()
        try
            let stat_stub = new CStatus_Stub()
            let conf = getDefaultConf testfname
            let k1 = new HKiller() :> IKiller
            let src = getCmdSource k1
            CreateZeroFile testfname ( 512 * 16 )

            let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
            f.Format ( itt_me.fromPrim 0u ) src
            |> GlbFunc.RunSync

            k1.NoticeTerminate()
        finally
            GlbFunc.DeleteFile( testfname )
        
    [<Fact>]
    member _.MediaControl_001() =
        let k1 = new HKiller() :> IKiller
        let testfname = Path.GetTempFileName()
        try
            let stat_stub = new CStatus_Stub()
            let conf = getDefaultConf testfname
            CreateZeroFile testfname ( 512 * 16 )

            let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia

            let r =
                f.MediaControl( MediaCtrlReq.U_Debug( MediaCtrlReq.U_GetAllTraps() ) )
                |> Functions.RunTaskSynchronously
            match r with
            | MediaCtrlRes.U_Unexpected( x ) ->
                Assert.StartsWith( "Plain file media does not support media controls", x )
            | _ ->
                Assert.Fail __LINE__

            k1.NoticeTerminate()
        finally
            GlbFunc.DeleteFile( testfname )
        
    [<Fact>]
    member _.GetSubMedia_001() =
        let k1 = new HKiller() :> IKiller
        let testfname = Path.GetTempFileName()
        try
            let stat_stub = new CStatus_Stub()
            let conf = getDefaultConf testfname
            CreateZeroFile testfname ( 512 * 16 )

            let f = new PlainFileMedia( stat_stub, conf, k1, lun_me.fromPrim 1UL, 1u ) :> IMedia
            Assert.Empty( f.GetSubMedia() )

            k1.NoticeTerminate()
        finally
            GlbFunc.DeleteFile( testfname )
