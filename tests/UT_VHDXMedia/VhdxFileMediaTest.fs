//=============================================================================
// Haruka Software Storage.
// VhdxFileMediaTest.fs : Test cases for VhdxFileMedia class.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.VHDXMedia

//=============================================================================
// Import declaration

open System
open System.IO
open System.Text
open System.Threading.Tasks
open System.Collections.Generic
open System.Xml.Linq

open Xunit

open Haruka.Constants
open Haruka.Commons
open Haruka.IODataTypes
open Haruka.Media
open Haruka.Media.VhdxUtil
open Haruka.Test

//=============================================================================
// Type definitions

//=============================================================================
// Class implementation

type VhdxFileMedia_Test () =

    let defaultCommandSource : CommandSourceInfo = {
        I_TNexus = ITNexus( "initiator", isid_me.fromPrim 0UL, "target", tpgt_me.fromPrim 0us );
        CID = cid_me.fromPrim 0us;
        ConCounter = concnt_me.fromPrim 0;
        TSIH = tsih_me.fromPrim 0us;
        ProtocolService = CProtocolService_Stub();
        SessionKiller = new HKiller();
    }

    static member private CreateConfig ( fileName : string ) ( writeProtect : bool ) : TargetGroupConf.T_VHDXFile =
        {
            IdentNumber = mediaidx_me.fromPrim 0x23u;
            MediaName = "CreateInstanceTest";
            FileName = fileName;
            WriteProtect = writeProtect;
        }

    [<Fact>]
    member _.CreateInstance_Fail_001 () =
        task {
            let fname = Path.GetTempFileName()
            try
                do! File.WriteAllBytesAsync( fname, Array.zeroCreate<byte> 4096 )
                let config = VhdxFileMedia_Test.CreateConfig fname false
                let status = CStatus_Stub() :> IStatus
                let killer = HKiller() :> IKiller

                let! ex =
                    Assert.ThrowsAsync<VhdxMediaException>( fun () ->
                        VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
                    )
                Assert.StartsWith( "The VHDX file is too small", ex.Message )
            finally
                GlbFunc.DeleteFile fname
        }

    [<Fact>]
    member _.CreateInstance_Fail_002 () =
        task {
            let fname = Path.GetTempFileName()
            File.Delete fname

            let config = VhdxFileMedia_Test.CreateConfig fname false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! _ =
                Assert.ThrowsAsync<FileNotFoundException>( fun _ -> task {
                    let! _ = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
                    ()
                })
            ()
        }

    [<Theory>]
    [<InlineData( false )>]
    [<InlineData( true )>]
    member _.CreateInstance_Dynamic_001 ( writeProtect : bool ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let! before = VhdxReader.ReadVhdx fa
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName writeProtect
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller

            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u

            let mediaInterface = media :> IMedia
            Assert.StrictEqual( config.IdentNumber, mediaInterface.MediaIndex )
            Assert.StrictEqual( Blocksize.BS_512, mediaInterface.BlockSize )
            Assert.StrictEqual( writeProtect, mediaInterface.WriteProtect )
            Assert.Contains( fa.FileName, mediaInterface.DescriptString )

            let! after = VhdxReader.ReadVhdx fa
            if writeProtect then
                Assert.StrictEqual( before.LoadedVarHeader.DataWriteGuid, after.LoadedVarHeader.DataWriteGuid )
            else
                Assert.NotEqual( before.LoadedVarHeader.DataWriteGuid, after.LoadedVarHeader.DataWriteGuid )

            mediaInterface.Closing()
        } )

    [<Theory>]
    [<InlineData( false )>]
    [<InlineData( true )>]
    member _.CreateInstance_Differencing_001 ( writeProtect : bool ) =
        let testfunc ( _ : FileAccessor ) ( child : FileAccessor ) : Task =
            task {
                let! before = VhdxReader.ReadVhdx child
                let config = VhdxFileMedia_Test.CreateConfig child.FileName writeProtect
                let status = CStatus_Stub() :> IStatus
                let killer = HKiller() :> IKiller

                let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u

                let mediaInterface = media :> IMedia
                Assert.StrictEqual( config.IdentNumber, mediaInterface.MediaIndex )
                Assert.StrictEqual( Blocksize.BS_512, mediaInterface.BlockSize )
                Assert.StrictEqual( writeProtect, mediaInterface.WriteProtect )

                let! after = VhdxReader.ReadVhdx child
                if writeProtect then
                    Assert.StrictEqual( before.LoadedVarHeader.DataWriteGuid, after.LoadedVarHeader.DataWriteGuid )
                else
                    Assert.NotEqual( before.LoadedVarHeader.DataWriteGuid, after.LoadedVarHeader.DataWriteGuid )

                mediaInterface.Closing()
            }

        VhdxTestFunc.CreateDifferencingVHDXFileAndTest
            0x4000000UL Blocksize.BS_512 0x100000u 0x100000u
            testfunc

    [<Theory>]
    [<InlineData( false )>]
    [<InlineData( true )>]
    member _.CreateInstance_UnresolvedLog_001 ( writeProtect : bool ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {

            // Inject to updater to log
            let! str = VhdxReader.ReadVhdx fa
            let testDataPos4K = ( str.ImmHeader.LogOffset + ( uint64 str.ImmHeader.LogLength ) ) / 4096UL
            do! VhdxCorrupter.Inject fa [ sec4k_me.ofUInt64 testDataPos4K ]
            let! corrupted = VhdxReader.ReadVhdx fa
            Assert.NotStrictEqual( Guid.Empty, corrupted.LoadedVarHeader.LogGuid )
            Assert.NotEmpty( corrupted.Log )

            // test
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName writeProtect
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u

            // check
            let! after = VhdxReader.ReadVhdx fa
            if writeProtect then
                Assert.NotEmpty( after.Log )
                Assert.NotStrictEqual( Guid.Empty, after.LoadedVarHeader.LogGuid )
            else
                Assert.Empty( after.Log )
                Assert.StrictEqual( Guid.Empty, after.LoadedVarHeader.LogGuid )

            ( media :> IMedia ).Closing()
        } )

    [<Theory>]
    [<InlineData( false )>]
    [<InlineData( true )>]
    member _.CreateInstance_InvalidSectorBitmap_001 ( writeProtect : bool ) =
        VhdxTestFunc.CreateDifferencingVHDXFileAndTest
            0x4000000UL Blocksize.BS_512 0x100000u 0x100000u
            ( fun ( _ : FileAccessor ) ( child : FileAccessor ) -> task {

                // Write incorrect values to the sector bitmap
                // Note that payload 0 is PayloadNotPresent.
                let! before = VhdxReader.ReadVhdx child
                let sbEntry = before.BAT.SectorBitmap.[0]
                Array.fill sbEntry.Bitmap 0 4096 0xA5uy
                let sb4k = sbEntry.FileOffset / 4096UL |> sec4k_me.ofUInt64
                let! _ = VhdxWriter.WriteUpdatedSB child before before.LoadedVarHeader
                            [| struct( sb4k, ArraySegment<byte>( sbEntry.Bitmap, 0, 4096 ) ) |]

                // test
                let config = VhdxFileMedia_Test.CreateConfig child.FileName writeProtect
                let status = CStatus_Stub() :> IStatus
                let killer = HKiller() :> IKiller
                let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u

                let! after = VhdxReader.ReadVhdx child
                let afterBitmap = after.BAT.SectorBitmap.[0].Bitmap
                for i = 0 to 4095 do
                    if writeProtect then
                        Assert.StrictEqual( 0xA5uy, afterBitmap.[i] )
                    else
                        Assert.StrictEqual( 0x00uy, afterBitmap.[i] )

                ( media :> IMedia ).Closing()
            } )

    [<Fact>]
    member _.Terminate_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {

            // open
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            Assert.True( media.IsOpened() )

            // test
            ( media :> IMedia ).Terminate()
            Assert.False( media.IsOpened() )

            // Run again
            ( media :> IMedia ).Terminate()
            Assert.False( media.IsOpened() )
        } )

    [<Fact>]
    member _.Terminate_002 () =
        let testfunc ( _ : FileAccessor ) ( child : FileAccessor ) : Task = task {
            // open
            let config = VhdxFileMedia_Test.CreateConfig child.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            Assert.True( media.IsOpened() )

            // test
            ( media :> IMedia ).Terminate()
            Assert.False( media.IsOpened() )
        }
        VhdxTestFunc.CreateDifferencingVHDXFileAndTest 0x100000UL Blocksize.BS_512 0x100000u 0x100000u testfunc

    [<Fact>]
    member _.Terminate_Fail_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            // open
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            Assert.True( media.IsOpened() )

            // Cause the CloseAllFiles method to fail
            let caller = PrivateCaller( media )
            let m_FileAccessors = caller.GetField( "m_FileAccessors" ) :?> FileAccessor[]
            caller.SetField( "m_FileAccessors", null )

            // test ( faield )
            let ex =
                Assert.Throws<NullReferenceException>( fun () ->
                    ( media :> IMedia ).Terminate()
                )
            Assert.NotNull( ex )

            // Run again
            caller.SetField( "m_FileAccessors", m_FileAccessors )
            ( media :> IMedia ).Terminate()
            Assert.False( media.IsOpened() )
        } )

    [<Fact>]
    member _.Initialize_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            try
                Assert.True( media.IsOpened() )
                ( media :> IMedia ).Initialize()    // nothing to do
                Assert.True( media.IsOpened() )
                ( media :> IMedia ).Terminate()
                Assert.False( media.IsOpened() )
                ( media :> IMedia ).Initialize()    // nothing to do
                Assert.False( media.IsOpened() )
            finally
                ( media :> IMedia ).Terminate()
        } )

    [<Fact>]
    member _.Closing_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            // open
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            Assert.True( media.IsOpened() )

            // Same as the Terminate method
            ( media :> IMedia ).Closing()
            Assert.False( media.IsOpened() )
        } )

    [<Fact>]
    member _.TestUnitReady_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            try
                Assert.True( media.IsOpened() )
                let r1 = ( media :> IMedia ).TestUnitReady ( itt_me.fromPrim 0u ) defaultCommandSource
                Assert.StrictEqual( ValueNone, r1 )
                Assert.True( media.IsOpened() )

                ( media :> IMedia ).Closing()
                Assert.False( media.IsOpened() )
                let r2 = ( media :> IMedia ).TestUnitReady ( itt_me.fromPrim 0u ) defaultCommandSource
                Assert.StrictEqual( ASCCd.MEDIUM_NOT_PRESENT, r2.Value )
            finally
                ( media :> IMedia ).Closing()
        } )

    [<Fact>]
    member _.ReadCapacity_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            try
                Assert.True( media.IsOpened() )
                let r = ( media :> IMedia ).ReadCapacity ( itt_me.fromPrim 0u ) defaultCommandSource
                Assert.StrictEqual( blkcnt_me.ofUInt64( 0x4000000UL / 512UL ), r )
            finally
                ( media :> IMedia ).Closing()
        } )

    // Cases where access outside the bounds of a virtual disk image results in failure
    [<Theory>]
    [<InlineData( 131072UL, 1 )>]
    [<InlineData( 131071UL, 2 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 1 )>]
    member _.Read_OutOfRange_001 ( lba : uint64 ) ( sectorCount : int32 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            let imedia = media :> IMedia
            try
                let buffer = Array.zeroCreate<byte> ( sectorCount * 512 )
                let! ex =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                        let! _ = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 lba ) ( ArraySegment buffer )
                        ()
                    })
                Assert.StartsWith( "Out of media capacity", ex.Message )
            finally
                imedia.Closing()
        } )

    // Cases involving other, unspecified errors
    [<Fact>]
    member _.Read_Fail_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            // open
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            let imedia = media :> IMedia

            try
                // Alters the state of payload 0
                let caller = PrivateCaller( media )
                let structures = caller.GetField( "m_Structures" ) :?> VhdxStructures[]
                structures.[0].BAT.Payloads.[0] <- {
                    structures.[0].BAT.Payloads.[0] with
                        State = BatEntryStatePB.PayloadFullyPresent;
                        FileOffset = 0xFFFFFFFFFFFFFFFFUL;
                }

                // Read the first block of payload 0.
                let buffer = Array.create 512 0xA5uy
                let! ex =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                        let! _ = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource blkcnt_me.zero64 ( ArraySegment buffer )
                        ()
                    })
                Assert.StartsWith( "Unexpected VHDX media exception", ex.Message )

            finally
                imedia.Closing()
        } )

    // A case where unflushed logs exist and the file has been opened in read-only mode.
    [<Fact>]
    member _.Read_Dynamic_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let rawfname = Path.GetTempFileName()
            try
                let! beforeStr = VhdxReader.ReadVhdx fa

                // Set the state such that a region is allocated to payload 0.
                beforeStr.BAT.Payloads.[0] <- {
                    beforeStr.BAT.Payloads.[0] with
                        State = BatEntryStatePB.PayloadFullyPresent;
                        FileOffset = fa.FileSize;
                }

                // Log the allocation of regions
                let batSector =
                    ( beforeStr.BAT.BATRegionOffset + 8UL * beforeStr.BAT.Payloads.[0].BatEntryIndex ) / 4096UL
                    |> sec4k_me.ofUInt64
                let data = PooledBuffer.RentAndInit 4096
                VhdxWriter.CreateBATEntryTableFrom4KSectorNumber beforeStr.BAT batSector data.Array
                let updates = [| struct( batSector, data ) |]
                let logGuid = Guid.NewGuid()
                let logEntry = VhdxCorrupter.CreateLogEntry updates 0u 10UL logGuid fa.FileSize ( fa.FileSize + 0x100000UL )
                do! VhdxCorrupter.WriteLogEntry fa beforeStr.ImmHeader 0u List.empty logEntry
                data.Return()
                logEntry.Return()

                // update header
                let varHeader = {
                    beforeStr.LoadedVarHeader with
                        LogGuid = logGuid;
                        SequenceNumber = beforeStr.LoadedVarHeader.SequenceNumber + 1UL;
                }
                let! _ = VhdxCommons.UpdateHeader fa beforeStr.ImmHeader varHeader

                // Open in read-only mode.
                let config = VhdxFileMedia_Test.CreateConfig fa.FileName true
                let status = CStatus_Stub() :> IStatus
                let killer = HKiller() :> IKiller
                let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
                let imedia = media :> IMedia

                try
                    // Verify that unflushed logs exist.
                    let! afterOpen = VhdxReader.ReadVhdx fa
                    Assert.NotEmpty( afterOpen.Log )
                    Assert.StrictEqual( fa.FileSize + 0x100000UL, afterOpen.LastFileSize_AtLoaded )
                    Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, afterOpen.BAT.Payloads.[0].State )

                    // Read the logical block with a payload of 0.
                    let buffer = Array.create 512 0xA5uy
                    let! readCount = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 1UL ) ( ArraySegment buffer )
                    Assert.StrictEqual( 512, readCount )
                    Assert.All( buffer, fun itr -> Assert.StrictEqual( 0uy, itr ) )
                finally
                    imedia.Closing()
            finally
                GlbFunc.DeleteFile rawfname
        } )

    // Access to a region spanning two payload blocks.
    [<Fact>]
    member _.Read_Dynamic_002 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let rawfname = Path.GetTempFileName()
            try
                // Allocate an area to payload 0
                let testData = Array.init 512 ( fun i -> byte ( i % 251 ) )
                File.WriteAllBytes( rawfname, testData )
                do! VhdxWriter.Write fa rawfname ( blkcnt_me.ofUInt64 2047UL )

                // open
                let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
                let status = CStatus_Stub() :> IStatus
                let killer = HKiller() :> IKiller
                let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
                let imedia = media :> IMedia

                try
                    // Read the last block of payload 0 and the first block of payload 1.
                    let buffer = Array.create 1024 0xA5uy
                    let! readCount = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 2047UL ) ( ArraySegment buffer )
                    Assert.StrictEqual( 1024, readCount )
                    Assert.Equal( testData, buffer.[0..511] )
                    Assert.All( ArraySegment( buffer, 512, 512 ), fun itr -> Assert.StrictEqual( 0uy, itr ) )
                finally
                    imedia.Closing()
            finally
                GlbFunc.DeleteFile rawfname
        } )

    static member m_Read_Dynamic_003_data : obj[][] = [|
        [| BatEntryStatePB.PayloadUndefined |]
        [| BatEntryStatePB.PayloadZero |]
        [| BatEntryStatePB.PayloadUnapped |]
    |]

    // Test cases for accessing three types of unallocated payload blocks.
    [<Theory>]
    [<MemberData( "m_Read_Dynamic_003_data" )>]
    member _.Read_Dynamic_003 ( payloadState : BatEntryStatePB ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            // open
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            let imedia = media :> IMedia

            try
                // Alters the state of payload 1
                let caller = PrivateCaller( media )
                let structures = caller.GetField( "m_Structures" ) :?> VhdxStructures[]
                structures.[0].BAT.Payloads.[1] <- { structures.[0].BAT.Payloads.[1] with State = payloadState }

                // Read the first block of payload 1.
                let buffer = Array.create 512 0xA5uy
                let! readCount = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 2048UL ) ( ArraySegment buffer )
                Assert.StrictEqual( 512, readCount )
                Assert.All( buffer, fun itr -> Assert.StrictEqual( 0uy, itr ) )
            finally
                ( media :> IMedia ).Closing()
        } )

    // A test case that reads data into a specific region within an array.
    [<Fact>]
    member _.Read_Dynamic_004 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let rawfname = Path.GetTempFileName()
            try
                // Write test data to the first two blocks.
                let testData = Array.init 1024 ( fun i -> byte ( i % 239 ) )
                File.WriteAllBytes( rawfname, testData )
                do! VhdxWriter.Write fa rawfname blkcnt_me.zero64

                // open
                let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
                let status = CStatus_Stub() :> IStatus
                let killer = HKiller() :> IKiller
                let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
                let imedia = media :> IMedia
                try
                    // Read the first two blocks.
                    let buffer = Array.create 1536 0xA5uy
                    let segment = ArraySegment<byte>( buffer, 256, 1024 )
                    let! readCount = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource blkcnt_me.zero64 segment

                    // Read only into the specified buffer segment; the areas before and after remain unchanged.
                    Assert.StrictEqual( 1024, readCount )
                    Assert.Equal( testData, buffer.[256..1279] )
                    Assert.All( ArraySegment( buffer, 0, 256 ), fun itr -> Assert.StrictEqual( 0xA5uy, itr ) )
                    Assert.All( ArraySegment( buffer, 1280, 256 ), fun itr -> Assert.StrictEqual( 0xA5uy, itr ) )

                finally
                    ( media :> IMedia ).Closing()
            finally
                GlbFunc.DeleteFile rawfname
        } )

    // Read from a differencing VHDX file.
    // The case where a child payload block is `PayloadPartiallyPresent`
    [<Fact>]
    member _.Read_Differencing_001 () =
        task {
            let parentName = Path.GetTempFileName()
            let childName = Path.GetTempFileName()
            let parentRawName = Path.GetTempFileName()
            let child0RawName = Path.GetTempFileName()
            let child2048RawName = Path.GetTempFileName()
            let parentFA = FileAccessor( parentName, 1u, false )
            let childFA = FileAccessor( childName, 1u, false )
            try
                // Fill parent payload block 0
                do! VhdxCreator.Create None parentFA 0x100000u 0x100000u false 0x4000000UL Blocksize.BS_512
                let parentData = Array.init 0x100000 ( fun _ -> Random.Shared.Next() |> byte )
                File.WriteAllBytes( parentRawName, parentData )
                do! VhdxWriter.Write parentFA parentRawName blkcnt_me.zero64

                // Create a child VHDX file.
                // Write data to LBA 0 and LBA 2048.
                do! VhdxCreator.Create ( Some parentFA ) childFA 0x100000u 0x100000u false 0x4000000UL Blocksize.BS_512
                let child0Data = Array.init 512 ( fun _ -> Random.Shared.Next() |> byte )
                let child2048Data = Array.init 512 ( fun _ -> Random.Shared.Next() |> byte )
                File.WriteAllBytes( child0RawName, child0Data )
                File.WriteAllBytes( child2048RawName, child2048Data )
                do! VhdxWriter.Write childFA child0RawName blkcnt_me.zero64
                do! VhdxWriter.Write childFA child2048RawName ( blkcnt_me.ofUInt64 2048UL )

                // Open
                let config = VhdxFileMedia_Test.CreateConfig childFA.FileName false
                let status = CStatus_Stub() :> IStatus
                let killer = HKiller() :> IKiller
                let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
                let imedia = media :> IMedia
                try
                    // Read LBA 0 and 1
                    let data0 = Array.zeroCreate<byte> 1024
                    let! readCount0 = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 0UL ) ( ArraySegment data0 )
                    Assert.StrictEqual( 1024, readCount0 )
                    Assert.Equal( child0Data, data0.[ 0 .. 511 ] )
                    Assert.Equal( parentData.[ 512 .. 1023 ], data0.[ 512 .. 1023 ] )

                    // Read LBA 2048 and 2049
                    let data2048 = Array.zeroCreate<byte> 1024
                    let! readCount2048 = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 2048UL ) ( ArraySegment data2048 )
                    Assert.StrictEqual( 1024, readCount2048 )
                    Assert.Equal( child2048Data, data2048.[ 0 .. 511 ] )
                    Assert.All( ArraySegment( data2048, 512, 512 ), fun itr -> Assert.StrictEqual( 0uy, itr ) )

                finally
                    imedia.Closing()
            finally
                parentFA.Close()
                childFA.Close()
                GlbFunc.DeleteFile parentRawName
                GlbFunc.DeleteFile child0RawName
                GlbFunc.DeleteFile child2048RawName
                GlbFunc.DeleteFile parentName
                GlbFunc.DeleteFile childName
        }

    // Read from a differencing VHDX file.
    // The case where a child payload block is `PayloadNotPresent`
    [<Fact>]
    member _.Read_Differencing_002 () =
        task {
            let parentName = Path.GetTempFileName()
            let childName = Path.GetTempFileName()
            let parentRawName = Path.GetTempFileName()
            let parentFA = FileAccessor( parentName, 1u, false )
            let childFA = FileAccessor( childName, 1u, false )
            try
                // Fill parent payload block 0
                do! VhdxCreator.Create None parentFA 0x100000u 0x100000u false 0x4000000UL Blocksize.BS_512
                let parentData = Array.init 0x100000 ( fun _ -> Random.Shared.Next() |> byte )
                File.WriteAllBytes( parentRawName, parentData )
                do! VhdxWriter.Write parentFA parentRawName blkcnt_me.zero64

                // Create child VHDX file.
                do! VhdxCreator.Create ( Some parentFA ) childFA 0x100000u 0x100000u false 0x4000000UL Blocksize.BS_512

                // open
                let config = VhdxFileMedia_Test.CreateConfig childFA.FileName false
                let status = CStatus_Stub() :> IStatus
                let killer = HKiller() :> IKiller
                let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
                let imedia = media :> IMedia
                try
                    // Read LBA 0
                    let data0 = Array.zeroCreate<byte> 512
                    let! readCount0 = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 0UL ) ( ArraySegment data0 )
                    Assert.StrictEqual( 512, readCount0 )
                    Assert.Equal( parentData.[ 0 .. 511 ], data0 )

                    // Read LBA 2048
                    let data2048 = Array.zeroCreate<byte> 512
                    let! readCount2048 = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 2048UL ) ( ArraySegment data2048 )
                    Assert.StrictEqual( 512, readCount2048 )
                    Assert.All( data2048, fun itr -> Assert.StrictEqual( 0uy, itr ) )
                finally
                    imedia.Closing()
            finally
                parentFA.Close()
                childFA.Close()
                GlbFunc.DeleteFile parentRawName
                GlbFunc.DeleteFile parentName
                GlbFunc.DeleteFile childName
        }

    [<Fact>]
    member _.Format_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            try
                Assert.True( media.IsOpened() )
                do! ( media :> IMedia ).Format( itt_me.fromPrim 0u ) defaultCommandSource    // nothing to do
                Assert.True( media.IsOpened() )

                ( media :> IMedia ).Terminate()
                Assert.False( media.IsOpened() )
                let! ex =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ ->
                        ( media :> IMedia ).Format( itt_me.fromPrim 0u ) defaultCommandSource
                    )
                Assert.StartsWith( "File is already closed", ex.Message )
                Assert.False( media.IsOpened() )
            finally
                ( media :> IMedia ).Terminate()
        } )

    [<Fact>]
    member _.NotifyLUReset_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            try
                Assert.True( media.IsOpened() )
                ( media :> IMedia ).NotifyLUReset ValueNone ValueNone
                Assert.False( media.IsOpened() )

                ( media :> IMedia ).NotifyLUReset ValueNone ValueNone
                Assert.False( media.IsOpened() )

            finally
                ( media :> IMedia ).Terminate()
        } )

    [<Fact>]
    member _.GetSubMedia_001 () =
        let status = CStatus_Stub() :> IStatus
        let config = VhdxFileMedia_Test.CreateConfig "" false
        let killer = HKiller() :> IKiller
        let fa = FileAccessor( "a.txt", 1u, true, ( fun _ _ _ _ -> new Stream_Stub( p_get_Length = fun _ -> 0x400000L ) ), ( fun _ -> true ) )
        let str = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let lm = VhdxLogManager( lun_me.zero, fa, str.ImmHeader, str.LoadedVarHeader )
        let m = VhdxFileMedia( status, config, killer, lun_me.zero, 1u, [| fa |], [| str |], lm, HManualTimer(), 1L )
        let r = ( m :> IMedia ).GetSubMedia()
        Assert.Empty r

    // If opened with WriteProtect=true, calls to the Write method are denied.
    [<Fact>]
    member _.Write_ReadOnly_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName true
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            let imedia = media :> IMedia
            try
                let data = Array.create 512 0xA5uy
                let! ex =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                        let! _ = imedia.Write ( itt_me.fromPrim 0u ) defaultCommandSource blkcnt_me.zero64 0UL ( ArraySegment data )
                        ()
                    } )
                Assert.StartsWith( "Write protected.", ex.Message )
            finally
                imedia.Closing()
        } )

    [<Theory>]
    [<InlineData( 131072UL,             0UL,                  1 )>]
    [<InlineData( 131072UL,             1UL,                  0 )>]
    [<InlineData( 131071UL,             511UL,                2 )>]
    [<InlineData( 131071UL,             512UL,                1 )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 1024UL,               1 )>]
    [<InlineData( 1UL,                  0xFFFFFFFFFFFFFFFFUL, 1 )>]
    member _.Write_OutOfRange_001 ( lba : uint64 ) ( offset : uint64 ) ( count : int32 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            let imedia = media :> IMedia
            try
                let data = Array.zeroCreate<byte> count
                let! ex =
                    Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                        let! _ = imedia.Write ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 lba ) offset ( ArraySegment data )
                        ()
                    } )
                Assert.StartsWith( "Out of media capacity", ex.Message )
            finally
                imedia.Closing()
        } )

    [<Fact>]
    member _.Write_Fail_001 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            let imedia = media :> IMedia

            let caller = PrivateCaller( media )
            let structures = caller.GetField( "m_Structures" ) :?> VhdxStructures[]
            structures.[0].BAT.Payloads.[0] <- {
                structures.[0].BAT.Payloads.[0] with
                    State = BatEntryStatePB.PayloadFullyPresent
                    FileOffset = 0xFFFFFFFFFFFFFFFFUL
            }

            let data = Array.create 512 0xA5uy
            let! ex =
                Assert.ThrowsAsync<SCSIACAException>( fun _ -> task {
                    let! _ = imedia.Write ( itt_me.fromPrim 0u ) defaultCommandSource blkcnt_me.zero64 0UL ( ArraySegment data )
                    ()
                } )
            Assert.StartsWith( "Unexpected VHDX media exception", ex.Message )

            imedia.Closing()
        } )

    [<Theory>]
    [<InlineData( 0UL,      0UL,   1024 )>]
    [<InlineData( 2047UL,   0UL,   512 )>]
    [<InlineData( 2047UL,   511UL, 512 )>]
    [<InlineData( 2048UL,   0UL,   1024 )>]
    [<InlineData( 131071UL, 511UL, 1 )>]
    [<InlineData( 131071UL, 0UL,   2 )>]
    [<InlineData( 0UL,      512UL, 1 )>]
    member _.Write_Dynamic_001 ( lba : uint64 ) ( offset : uint64 ) ( count : int32 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            let imedia = media :> IMedia
            try
                let source = Array.init ( count + 512 ) ( fun _ -> Random.Shared.Next() |> byte )
                let segment = ArraySegment<byte>( source, 256, count )
                let! written = imedia.Write ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 lba ) offset segment
                Assert.StrictEqual( count, written )

                let writeStart = lba * 512UL + offset
                let readStart = writeStart / 512UL
                let readStartLBA = blkcnt_me.ofUInt64 readStart
                let readEnd = ( writeStart + uint64 count + 511UL ) / 512UL
                let readCount = int32 ( ( readEnd - readStart ) * 512UL )
                let buffer = Array.zeroCreate<byte> readCount
                let! readWritten = imedia.Read ( itt_me.fromPrim 0u ) defaultCommandSource readStartLBA ( ArraySegment buffer )
                Assert.StrictEqual( readCount, readWritten )

                let dataOffset = int32 ( writeStart - readStart * 512UL )
                Assert.Equal( source.[ 256 .. 255 + count ], buffer.[ dataOffset .. dataOffset + count - 1 ] )
            finally
                imedia.Closing()
        } )

    // Writing to a payload block that is in the PayloadFullyPresent state
    [<Fact>]
    member _.Write_Dynamic_002 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            let rmdfname = Path.GetTempFileName()
            try
                // allocate payload block 0
                GlbFunc.CreateRandomFile rmdfname 512
                do! VhdxWriter.Write fa rmdfname blkcnt_me.zero64

                // open VHDX file
                let! structures = VhdxReader.ReadVhdx fa
                Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, structures.BAT.Payloads.[0].State )
                Assert.Empty structures.Log

                let logManager = VhdxLogManager( lun_me.zero, fa, structures.ImmHeader, structures.LoadedVarHeader )
                let status = CStatus_Stub() :> IStatus
                let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
                let killer = HKiller() :> IKiller
                let media = VhdxFileMedia( status, config, killer, lun_me.zero, 1u, [| fa |], [| structures |], logManager, HManualTimer(), 1L )
                let imedia = media :> IMedia

                try
                    // write date to payload block 0
                    let originalFileSize = fa.FileSize
                    let data = Array.create 512 0xA5uy
                    let! written = imedia.Write ( itt_me.fromPrim 0u ) defaultCommandSource blkcnt_me.zero64 0UL ( ArraySegment data )
                    Assert.StrictEqual( 512, written )

                    // The file size remains the same.
                    Assert.StrictEqual( originalFileSize, fa.FileSize )

                    // The state of payload block 0 remains unchanged, and no logs are output.
                    let! after = VhdxReader.ReadVhdx fa
                    Assert.Empty after.Log
                    Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, after.BAT.Payloads.[0].State )
                finally
                    imedia.Closing()
            finally
                GlbFunc.DeleteFile rmdfname
        } )

    static member m_Write_Dynamic_003_data : obj[][] = [|
        [| BatEntryStatePB.PayloadNotPresent |]
        [| BatEntryStatePB.PayloadUndefined |]
        [| BatEntryStatePB.PayloadZero |]
        [| BatEntryStatePB.PayloadUnapped |]
    |]

    // Writing to a payload block whose region is unallocated
    [<Theory>]
    [<MemberData( "m_Write_Dynamic_003_data" )>]
    member _.Write_Dynamic_003 ( payloadState : BatEntryStatePB ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            // open
            let! structures = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, structures.ImmHeader, structures.LoadedVarHeader )
            let status = CStatus_Stub() :> IStatus
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let killer = HKiller() :> IKiller
            let mtimer = HManualTimer()
            let media = VhdxFileMedia( status, config, killer, lun_me.zero, 1u, [| fa |], [| structures |], logManager, mtimer, -1L )
            let imedia = media :> IMedia

            try
                // update status of the payload block 0
                let caller = PrivateCaller( media )
                let mediaStructures = caller.GetField( "m_Structures" ) :?> VhdxStructures[]
                mediaStructures.[0].BAT.Payloads.[0] <- {
                    mediaStructures.[0].BAT.Payloads.[0] with
                        State = payloadState
                        FileOffset = 0UL
                }

                // write data
                let originalFileSize = fa.FileSize
                let data = Array.create 512 0xA5uy
                let! written = imedia.Write ( itt_me.fromPrim 0u ) defaultCommandSource blkcnt_me.zero64 0UL ( ArraySegment data )
                Assert.StrictEqual( 512, written )

                // The expansion of the file size
                Assert.True( fa.FileSize > originalFileSize )

                // Verify that an update log is recorded and that region is allocated in payload block 0.
                let! after = VhdxReader.ReadVhdx fa
                Assert.NotEmpty after.Log
                Assert.NotStrictEqual( Guid(), after.LoadedVarHeader.LogGuid )
                Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, mediaStructures.[0].BAT.Payloads.[0].State )
                Assert.NotEqual( 0UL, mediaStructures.[0].BAT.Payloads.[0].FileOffset )

                // flush log
                do! mtimer.Trigger();
                let! after2 = VhdxReader.ReadVhdx fa
                Assert.Empty after2.Log
                Assert.StrictEqual( Guid(), after2.LoadedVarHeader.LogGuid )
                Assert.StrictEqual( BatEntryStatePB.PayloadFullyPresent, after2.BAT.Payloads.[0].State )
                Assert.StrictEqual( mediaStructures.[0].BAT.Payloads.[0].FileOffset, after2.BAT.Payloads.[0].FileOffset )

            finally
                imedia.Closing()
        } )

    // As long as the time remains within the `LogFlushIdleTimeout` duration,
    // the log will not be flushed, even if `OnTimer` is executed.
    [<Fact>]
    member _.Write_Dynamic_004 () =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            // open
            let! structures = VhdxReader.ReadVhdx fa
            let logManager = VhdxLogManager( lun_me.zero, fa, structures.ImmHeader, structures.LoadedVarHeader )
            let status = CStatus_Stub() :> IStatus
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let killer = HKiller() :> IKiller
            let mtimer = HManualTimer()
            let media = VhdxFileMedia( status, config, killer, lun_me.zero, 1u, [| fa |], [| structures |], logManager, mtimer, 0x7FFFFFFFFFFFFFFFL )
            let imedia = media :> IMedia

            try
                // write data
                let data = Array.create 512 0xA5uy
                let! written = imedia.Write ( itt_me.fromPrim 0u ) defaultCommandSource blkcnt_me.zero64 0UL ( ArraySegment data )
                Assert.StrictEqual( 512, written )

                let! after = VhdxReader.ReadVhdx fa
                Assert.NotEmpty after.Log
                Assert.NotStrictEqual( Guid(), after.LoadedVarHeader.LogGuid )

                // flush log ( The log is not flushed. )
                do! mtimer.Trigger();
                let! after2 = VhdxReader.ReadVhdx fa
                Assert.NotEmpty after2.Log
                Assert.NotStrictEqual( Guid(), after2.LoadedVarHeader.LogGuid )
            finally
                imedia.Closing()
        } )

    [<Theory>]
    [<InlineData( 0UL,      0UL   )>]
    [<InlineData( 131071UL, 512UL )>]   // Writing 0 bytes to a 1-byte location outside the media size range is permitted.
    [<InlineData( 131072UL, 0UL   )>]   // Same as above
    member _.Write_ZeroByte_001 ( lba : uint64 ) ( offset : uint64 ) =
        VhdxTestFunc.CreateDynamicVHDXFileAndTest ( fun fa -> task {
            // open
            let config = VhdxFileMedia_Test.CreateConfig fa.FileName false
            let status = CStatus_Stub() :> IStatus
            let killer = HKiller() :> IKiller
            let! media = VhdxFileMedia.CreateInstance status ( objidx_me.NewID() ) config killer lun_me.zero 1u
            let imedia = media :> IMedia

            try
                let originalFileSize = fa.FileSize
                let data = Array.empty<byte>
                let! written = imedia.Write ( itt_me.fromPrim 0u ) defaultCommandSource ( blkcnt_me.ofUInt64 lba ) offset ( ArraySegment data )
                Assert.StrictEqual( 0, written )
                Assert.StrictEqual( originalFileSize, fa.FileSize )

                let! after = VhdxReader.ReadVhdx fa
                let lbablk = lba + ( offset / 512UL ) |> blkcnt_me.ofUInt64
                let struct( pbidx, _ ) = VhdxCommons.LBAtoPayloadBlockIndex lbablk after
                if int32 pbidx < after.BAT.Payloads.Length then
                    Assert.StrictEqual( BatEntryStatePB.PayloadNotPresent, after.BAT.Payloads.[ int32 pbidx ].State )
                Assert.Empty after.Log
            finally
                imedia.Closing()
        } )

    [<Fact>]
    member _.Write_Differencing_001 () =
        let testfunc ( parentFA : FileAccessor ) ( childFA : FileAccessor ) : Task = task {

            // Read both VHDX files.
            let! pStr = VhdxReader.ReadVhdx parentFA
            let! cStr = VhdxReader.ReadVhdx childFA
            let allFA = [| parentFA; childFA; |]
            let allStr = [| pStr; cStr; |]

            Assert.True cStr.VDI.HasParent
            Assert.StrictEqual( BatEntryStatePB.PayloadNotPresent, cStr.BAT.Payloads.[0].State )

            // open
            let logManager = VhdxLogManager( lun_me.zero, childFA, cStr.ImmHeader, cStr.LoadedVarHeader )
            let status = CStatus_Stub() :> IStatus
            let config = VhdxFileMedia_Test.CreateConfig childFA.FileName false
            let killer = HKiller() :> IKiller
            let mtimer = HManualTimer()
            let media = VhdxFileMedia( status, config, killer, lun_me.zero, 1u, allFA, allStr, logManager, mtimer, -1L )
            let imedia = media :> IMedia

            try
                let originalFileSize = childFA.FileSize
                let originalLogGuid = cStr.LoadedVarHeader.LogGuid

                // write data to payload block 0
                let data = Array.create 512 0xA5uy
                let! written = imedia.Write ( itt_me.fromPrim 0u ) defaultCommandSource blkcnt_me.zero64 0UL ( ArraySegment data )
                Assert.StrictEqual( 512, written )

                // The expansion of the file size
                Assert.True( childFA.FileSize > originalFileSize )

                // Verify the updates to the payload blocks and sector bitmaps.
                Assert.StrictEqual( BatEntryStatePB.PayloadPartiallyPresent, cStr.BAT.Payloads.[0].State )
                Assert.StrictEqual( BatEntryStateSB.SectorBitmapPresent, cStr.BAT.SectorBitmap.[0].SBState )
                Assert.StrictEqual( 0x01uy, cStr.BAT.SectorBitmap.[0].Bitmap.[0] )

                let! after = VhdxReader.ReadVhdx childFA
                Assert.NotStrictEqual( Guid(), after.LoadedVarHeader.LogGuid )
                Assert.NotEmpty after.Log
                Assert.NotEqual( originalLogGuid, after.LoadedVarHeader.LogGuid )

                // flush log
                do! mtimer.Trigger();
                let! after2 = VhdxReader.ReadVhdx childFA
                Assert.StrictEqual( Guid(), after2.LoadedVarHeader.LogGuid )
                Assert.Empty after2.Log
                Assert.StrictEqual( BatEntryStatePB.PayloadPartiallyPresent, after2.BAT.Payloads.[0].State )
            finally
                imedia.Closing()

        }
        VhdxTestFunc.CreateDifferencingVHDXFileAndTest 0x4000000UL Blocksize.BS_512 0x100000u 0x100000u testfunc

