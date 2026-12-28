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


