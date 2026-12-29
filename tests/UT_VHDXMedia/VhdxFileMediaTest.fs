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

