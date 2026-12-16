//=============================================================================
// Haruka Software Storage.
// VhdxXmlSerializerTest.fs : Test cases for VhdxXmlSerializer class.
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
open Haruka.Media.VhdxUtil
open Haruka.Test

//=============================================================================
// Type definitions

//=============================================================================
// Class implementation

type VhdxXmlSerializer_Test () =

    static member m_bytesToHex_001_data : obj[][] = [|
        [| null; ""; |];
        [| [||]; ""; |];
        [| [| 0uy |]; "00"; |];
        [| [| 0xFFuy |]; "ff"; |];
        [| [| 0x00uy; 0x10uy; 0xABuy; 0xFFuy |]; "0010abff"; |];
    |]

    [<Theory>]
    [<MemberData( "m_bytesToHex_001_data" )>]
    member _.bytesToHex_001 ( bytes : byte[] ) ( expected : string ) =
        let result = VhdxXmlSerializer.bytesToHex bytes
        Assert.Equal( expected, result )

    [<Fact>]
    member _.Serialize_Header_001 () =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let structures = {
            baseStructures with
                Creator = "<Haruka&Test>";
                ImmHeader = {
                    baseStructures.ImmHeader with
                        Checksum = 0x89ABCDEFu;
                        LogVersion = UInt16.MaxValue;
                        Version = UInt16.MaxValue;
                        LogLength = UInt32.MaxValue;
                        LogOffset = UInt64.MaxValue;
                        Offset = 0UL;
                        Index = Int32.MaxValue;
                };
                LoadedVarHeader = {
                    SequenceNumber = UInt64.MaxValue;
                    FileWriteGuid = Guid "11111111-1111-1111-1111-111111111111";
                    DataWriteGuid = Guid "22222222-2222-2222-2222-222222222222";
                    LogGuid = Guid "33333333-3333-3333-3333-333333333333";
                };
                Log = [];
                Region = {
                    baseStructures.Region with
                        EntryCount = 0u;
                        Entries = [];
                };
                VDI = {
                    baseStructures.VDI with
                        ParentLocator = Map.empty< string, string >;
                };
                BAT = {
                    baseStructures.BAT with
                        Payloads = Array.empty;
                        SectorBitmap = Array.empty;
                };
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml

        Assert.NotNull document.Root
        Assert.Equal( "VhdxStructures", document.Root.Name.LocalName )
        Assert.Equal( "<Haruka&Test>", document.Root.Element( XName.Get "FileTypeIdentifier" ).Value )
        let header = document.Root.Element( XName.Get "Header" )
        Assert.Equal( "0x89ABCDEF", header.Element( XName.Get "Checksum" ).Value )
        Assert.Equal( UInt64.MaxValue |> _.ToString(), header.Element( XName.Get "SequenceNumber" ).Value )
        Assert.Equal( "11111111-1111-1111-1111-111111111111", header.Element(XName.Get "FileWriteGuid").Value )
        Assert.Equal( UInt32.MaxValue |> _.ToString(), header.Element( XName.Get "LogLength" ).Value )
        Assert.Equal( UInt64.MaxValue |> _.ToString(), header.Element( XName.Get "LogOffset" ).Value )
        Assert.Equal( "0", header.Element( XName.Get "Offset" ).Value )
        Assert.Equal( Int32.MaxValue |> _.ToString(), header.Element( XName.Get "Index" ).Value )
        Assert.Empty( document.Root.Element( XName.Get "LogEntries" ).Elements() )
        Assert.Empty( document.Root.Element( XName.Get "RegionTable" ).Element( XName.Get "Entries" ).Elements() )
        Assert.Empty( document.Root.Element( XName.Get "VirtualDiskInfo" ).Element( XName.Get "ParentLocators" ).Elements() )
        Assert.Empty( document.Root.Element( XName.Get "BatEntries" ).Element( XName.Get "Payloads" ).Elements() )
        Assert.Empty( document.Root.Element( XName.Get "BatEntries" ).Element( XName.Get "SectorBitmaps" ).Elements() )

    [<Fact>]
    member _.Serialize_DataDescriptor_001 () =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let structures = {
            baseStructures with
                Log = [
                    {
                        Signature = 0x65676F6Cu;
                        Checksum = 0xA1B2C3D4u;
                        EntryLength = 4096u;
                        Tail = 0x12345678u;
                        SequenceNumber = 99UL;
                        DescriptorCount = 1u;
                        LogGuid = Guid "44444444-4444-4444-4444-444444444444";
                        FlushedFileOffset = 100UL;
                        LastFileOffset = 200UL;
                        Descriptors = [
                            LogDescriptor.Data {
                                DataSignature = 0x63736564u;
                                TrailingBytes = [| 0xDEuy; 0xADuy; 0xBEuy; 0xEFuy |];
                                LeadingBytes = [| 0x01uy; 0x23uy; 0x45uy; 0x67uy; 0x89uy; 0xABuy; 0xCDuy; 0xEFuy |];
                                FileOffset = 300UL;
                                SequenceNumber = 99UL;
                                ddIndex = 7u;
                            };
                        ];
                        DataSectors = [| [| 0xFEuy; 0xDCuy |] |] |> Array.toList;
                    };
                ];
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml
        let descriptor = document.Descendants( XName.Get "DataDescriptor" ) |> Seq.exactlyOne

        Assert.Equal( "deadbeef", descriptor.Element( XName.Get "TrailingBytes" ).Value )
        Assert.Equal( "0123456789abcdef", descriptor.Element( XName.Get "LeadingBytes" ).Value )
        Assert.Equal( "300", descriptor.Element( XName.Get "FileOffset" ).Value )
        Assert.Equal( "99", descriptor.Element( XName.Get "SequenceNumber" ).Value )
        Assert.Equal( "7", descriptor.Element( XName.Get "DataDescriptorIndex" ).Value )
        Assert.Equal( "1", ( document.Descendants( XName.Get "DataSectors.Length" ) |> Seq.exactlyOne ).Value )

    [<Fact>]
    member _.Serialize_ZeroDescriptor_001 () =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let structures = {
            baseStructures with
                Log = [
                    {
                        Signature = 0u;
                        Checksum = 0x01020304u;
                        EntryLength = 4096u;
                        Tail = 0x05060708u;
                        SequenceNumber = 42UL;
                        DescriptorCount = 1u;
                        LogGuid = Guid.Empty;
                        FlushedFileOffset = 500UL;
                        LastFileOffset = 600UL;
                        Descriptors = [
                            LogDescriptor.Zero {
                                ZeroSignature = 0u;
                                ZeroLength = 8192UL;
                                FileOffset = 700UL;
                                SequenceNumber = 42UL;
                            };
                        ];
                        DataSectors = [];
                    };
                ];
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml
        let descriptor = document.Descendants( XName.Get "ZeroDescriptor" ) |> Seq.exactlyOne

        Assert.Equal( "8192", descriptor.Element( XName.Get "ZeroLength" ).Value )
        Assert.Equal( "700", descriptor.Element( XName.Get "FileOffset" ).Value )
        Assert.Equal( "42", descriptor.Element( XName.Get "SequenceNumber" ).Value )
        Assert.Equal( "0", ( document.Descendants( XName.Get "DataSectors.Length" ) |> Seq.exactlyOne ).Value )

    [<Fact>]
    member _.Serialize_RegionNames_001 () =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let structures = {
            baseStructures with
                Region = {
                    baseStructures.Region with
                        EntryCount = 3u;
                        Entries = [
                            { Guid = VhdxCommons.REGENT_TYPE_BAT; FileOffset = 11UL; Length = 12u; Required = true; };
                            { Guid = VhdxCommons.REGENT_TYPE_METADATA; FileOffset = 21UL; Length = 22u; Required = false; };
                            { Guid = Guid.NewGuid(); FileOffset = 31UL; Length = 32u; Required = true; };
                        ];
                };
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml
        let names = document.Descendants( XName.Get "Name" ) |> Seq.map _.Value |> Seq.toArray

        Assert.Equal<string[]>( [| "BAT"; "Metadata"; "Region_2"; |], names )

    [<Fact>]
    member _.Serialize_ParentLocators_001 () =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 true
        let structures = {
            baseStructures with
                VDI = {
                    baseStructures.VDI with
                        ParentLocator = Map.ofList [
                            ( "relative", "child.vhdx" );
                            ( "absolute", "C:\\parent.vhdx" );
                        ];
                };
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml
        let parentLocators = document.Descendants( XName.Get "ParentLocator" ) |> Seq.toArray

        Assert.Equal( 2, parentLocators.Length )
        let valuesByKey =
            parentLocators
            |> Array.map ( fun element ->
                element.Element( XName.Get "Key" ).Value,
                element.Element( XName.Get "Value" ).Value
            )
            |> Map.ofArray
        Assert.Equal( "child.vhdx", valuesByKey.[ "relative" ] )
        Assert.Equal( "C:\\parent.vhdx", valuesByKey.[ "absolute" ] )

    [<Fact>]
    member _.Serialize_SectorBitmapPresent_001 () =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let bitmap = [|
            0x00uy; 0x11uy; 0x22uy; 0x33uy; 0x44uy; 0x55uy; 0x66uy; 0x77uy;
            0x88uy; 0x99uy; 0xAAuy; 0xBBuy; 0xCCuy; 0xDDuy; 0xEEuy; 0xFFuy;
            0x10uy; 0x20uy; 0x30uy; 0x40uy; 0x50uy; 0x60uy; 0x70uy; 0x80uy;
            0x90uy; 0xA0uy; 0xB0uy; 0xC0uy; 0xD0uy; 0xE0uy; 0xF0uy; 0x12uy
        |]
        let structures = {
            baseStructures with
                BAT = {
                    baseStructures.BAT with
                        ChunkRatio = 1UL;
                        Payloads = Array.empty;
                        SectorBitmap = [|
                            {
                                BatEntryIndex = 123UL;
                                SBState = BatEntryStateSB.SectorBitmapPresent;
                                FileOffset = 456UL;
                                Bitmap = bitmap;
                            };
                        |];
                }
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml
        let sectorBitmap = document.Descendants( XName.Get "SectorBitmap" ) |> Seq.exactlyOne

        Assert.Equal( "123", sectorBitmap.Element( XName.Get "BatEntryIndex" ).Value )
        Assert.Equal( "456", sectorBitmap.Element( XName.Get "FileOffset" ).Value )
        Assert.Equal( "32", sectorBitmap.Element( XName.Get "BitmapLength" ).Value )
        Assert.NotNull( sectorBitmap.Element( XName.Get "Bitmap" ) )
        Assert.Equal( 1, sectorBitmap.Descendants( XName.Get "Bitmap00000" ) |> Seq.length )

    [<Fact>]
    member _.Serialize_SectorBitmapPresent_002 () =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let structures = {
            baseStructures with
                BAT = {
                    baseStructures.BAT with
                        ChunkRatio = 1UL;
                        Payloads = Array.empty;
                        SectorBitmap = [|
                            {
                                BatEntryIndex = 123UL;
                                SBState = BatEntryStateSB.SectorBitmapPresent;
                                FileOffset = 456UL;
                                Bitmap = [||];
                            };
                        |];
                }
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml
        let sectorBitmap = document.Descendants( XName.Get "SectorBitmap" ) |> Seq.exactlyOne

        Assert.Equal( "123", sectorBitmap.Element( XName.Get "BatEntryIndex" ).Value )
        Assert.Equal( "456", sectorBitmap.Element( XName.Get "FileOffset" ).Value )
        Assert.Equal( "0", sectorBitmap.Element( XName.Get "BitmapLength" ).Value )

        let bitmapElement = sectorBitmap.Element( XName.Get "Bitmap" )
        Assert.NotNull bitmapElement
        Assert.Empty( bitmapElement.Elements() |> Seq.filter ( fun element -> element.Name.LocalName.StartsWith( "Bitmap", StringComparison.Ordinal ) ) )

    [<Fact>]
    member _.Serialize_SectorBitmapNotPresent_001 () =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let structures = {
            baseStructures with
                BAT = {
                    baseStructures.BAT with
                        Payloads = Array.empty;
                        SectorBitmap = [|
                            {
                                BatEntryIndex = 321UL;
                                SBState = BatEntryStateSB.SectorBitmapNotPresent;
                                FileOffset = 654UL;
                                Bitmap = [| 0xFFuy |];
                            };
                        |];
                }
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml
        let sectorBitmap = document.Descendants( XName.Get "SectorBitmap" ) |> Seq.exactlyOne

        Assert.Equal( "321", sectorBitmap.Element( XName.Get "BatEntryIndex" ).Value )
        Assert.Equal( "654", sectorBitmap.Element( XName.Get "FileOffset" ).Value )
        Assert.Empty( sectorBitmap.Elements( XName.Get "Bitmap" ) )

    [<Theory>]
    [<InlineData( 31, 1UL, 1 )>]
    [<InlineData( 32, 1UL, 1 )>]
    [<InlineData( 33, 1UL, 2 )>]
    [<InlineData( 65, 1UL, 3 )>]
    member _.Serialize_SectorBitmapLength_001 ( bitmapLength : int ) ( chunkRatio : uint64 ) ( expectedRowCount : int ) =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let bitmap = Array.init bitmapLength ( fun i -> byte ( i + 1 ) )
        let structures = {
            baseStructures with
                BAT = {
                    baseStructures.BAT with
                        ChunkRatio = chunkRatio;
                        Payloads = Array.empty;
                        SectorBitmap = [|
                            {
                                BatEntryIndex = 777UL;
                                SBState = BatEntryStateSB.SectorBitmapPresent;
                                FileOffset = 888UL;
                                Bitmap = bitmap;
                            };
                        |];
                }
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml
        let bitmapElement =
            document.Descendants( XName.Get "SectorBitmap" )
            |> Seq.exactlyOne
            |> fun sectorBitmap -> sectorBitmap.Element( XName.Get "Bitmap" )

        Assert.Equal( bitmapLength |> _.ToString(),
            ( document.Descendants( XName.Get "SectorBitmap" ) |> Seq.exactlyOne ).Element( XName.Get "BitmapLength" ).Value )

        let bitmapRows =
            bitmapElement.Elements()
            |> Seq.filter ( fun element -> element.Name.LocalName.StartsWith( "Bitmap", StringComparison.Ordinal ) )
            |> Seq.toArray
        Assert.Equal( expectedRowCount, bitmapRows.Length )
        Assert.True( bitmapRows.[0].Value.Contains( "01" ) )
        let lastByte = sprintf "%02x" bitmap.[bitmapLength - 1]
        Assert.True( bitmapRows.[bitmapRows.Length - 1].Value.Contains( lastByte ) )

    [<Theory>]
    [<InlineData( 10, 3UL, 3, 3, 4, 0 )>]
    [<InlineData( 10, 4UL, 2, 3, 2, 3 )>]
    [<InlineData( 10, 0UL, 10, 0, 0, 0 )>]
    member _.Serialize_SectorBitmapChunkRatio_001 ( bitmapLength : int ) ( chunkRatio : uint64 ) ( firstLength : int ) ( secondLength : int ) ( thirdLength : int ) ( fourthLength : int ) =
        let baseStructures = VhdxTestFunc.GenStructures 0x100000u 0x100000u 0x100000UL Blocksize.BS_512 false
        let bitmap = Array.init bitmapLength ( fun i -> byte ( i + 1 ) )
        let structures = {
            baseStructures with
                BAT = {
                    baseStructures.BAT with
                        ChunkRatio = chunkRatio;
                        Payloads = Array.empty;
                        SectorBitmap = [|
                            {
                                BatEntryIndex = 123UL;
                                SBState = BatEntryStateSB.SectorBitmapPresent;
                                FileOffset = 456UL;
                                Bitmap = bitmap;
                            };
                        |];
                }
        }

        let xml = VhdxXmlSerializer.Serialize structures
        let document = XDocument.Parse xml
        let bitmapElement =
            document.Descendants( XName.Get "SectorBitmap" )
            |> Seq.exactlyOne
            |> fun sectorBitmap -> sectorBitmap.Element( XName.Get "Bitmap" )

        let normalizedRatio = max chunkRatio 1UL |> int
        let correspondingIndexes =
            bitmapElement.Elements( XName.Get "CorrespondingPayloadIndex" )
            |> Seq.map ( fun element -> int element.Value )
            |> Seq.toArray

        Assert.Equal( normalizedRatio, correspondingIndexes.Length )

        let expectedIndexes = Array.init normalizedRatio ( fun i -> i )
        Assert.Equal<int[]>( expectedIndexes, correspondingIndexes )

        let chunkLengths =
            Array.init normalizedRatio ( fun j ->
                let spos = int ( int64 j * int64 bitmapLength / int64 normalizedRatio )
                let epos = int ( int64 ( j + 1 ) * int64 bitmapLength / int64 normalizedRatio )
                epos - spos
            )

        let expectedLengths =
            if chunkRatio = 0UL then [| firstLength |]
            elif normalizedRatio = 3 then [| firstLength; secondLength; thirdLength |]
            else [| firstLength; secondLength; thirdLength; fourthLength |]

        Assert.Equal<int[]>( expectedLengths, chunkLengths )
