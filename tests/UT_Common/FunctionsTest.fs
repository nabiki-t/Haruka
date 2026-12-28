//=============================================================================
// Haruka Software Storage.
// FunctionsTest.fs : Test cases for global functions defined at Functions.fs.
//

//=============================================================================
// Namespace declaration

namespace Haruka.Test.UT.Commons

//=============================================================================
// Import declaration

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open System.Runtime.Intrinsics.X86
open System.Collections.Generic
open System.Net

open Xunit

open Haruka.Constants
open Haruka.Commons
open Haruka.Test
open System.Net.Sockets

//=============================================================================
// Class implementation

type Functions_Test () =

    ///////////////////////////////////////////////////////////////////////////
    // Test cases

    [<Theory>]
    [<InlineData( 0, 4, 0 )>]
    [<InlineData( 1, 4, 1 )>]
    [<InlineData( 4, 4, 1 )>]
    [<InlineData( 5, 4, 2 )>]
    [<InlineData( -10, 3, -3 )>]
    [<InlineData( 10, -3, -3 )>]
    [<InlineData( -10, -3, 4 )>]
    [<InlineData( 0x7FFFFFFF, 0x7FFFFFFF, 1 )>]
    [<InlineData( 0x80000000, 0xC0000000, 2 )>]
    member _.CeilDiv_int32_001 ( v1 : int32 ) ( v2 : int32 ) ( v3 : int32 ) =
        Assert.StrictEqual( v3, Functions.CeilDiv v1 v2 )

    [<Theory>]
    [<InlineData( 0u, 4u, 0u )>]
    [<InlineData( 1u, 4u, 1u )>]
    [<InlineData( 4u, 4u, 1u )>]
    [<InlineData( 5u, 4u, 2u )>]
    [<InlineData( 0xFFFFFFF0u, 0x0FFFFFFFu, 16u )>]
    member _.CeilDiv_uint32_001 ( v1 : uint32 ) ( v2 : uint32 ) ( v3 : uint32 ) =
        Assert.StrictEqual( v3, Functions.CeilDiv v1 v2 )

    [<Theory>]
    [<InlineData( 0, 4, 0 )>]
    [<InlineData( 1, 4, 4 )>]
    [<InlineData( 4, 4, 4 )>]
    [<InlineData( 5, 4, 8 )>]
    [<InlineData( -10, 3, -9 )>]
    [<InlineData( 10, -3, 9 )>]
    [<InlineData( -10, -3, -12 )>]
    [<InlineData( 0x7FFFFFFF, 0x7FFFFFFF, 0x7FFFFFFF )>]
    [<InlineData( 0x80000000, 0xC0000000, 0x80000000 )>]
    member _.CeilUnit_int32_001 ( v1 : int32 ) ( v2 : int32 ) ( v3 : int32 ) =
        Assert.StrictEqual( v3, Functions.CeilUnit v1 v2 )

    [<Theory>]
    [<InlineData( 0u, 4u, 0u )>]
    [<InlineData( 1u, 4u, 4u )>]
    [<InlineData( 4u, 4u, 4u )>]
    [<InlineData( 5u, 4u, 8u )>]
    [<InlineData( 0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu )>]
    member _.CeilUnit_uint32_001 ( v1 : uint32 ) ( v2 : uint32 ) ( v3 : uint32 ) =
        Assert.StrictEqual( v3, Functions.CeilUnit v1 v2 )

    [<Theory>]
    [<InlineData( 0UL, 512, 0UL )>]
    [<InlineData( 511UL, 512, 1UL )>]
    [<InlineData( 512UL, 512, 1UL )>]
    [<InlineData( 513UL, 512, 2UL )>]
    [<InlineData( 4095UL, 4096, 1UL )>]
    [<InlineData( 4096UL, 4096, 1UL )>]
    [<InlineData( 4097UL, 4096, 2UL )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFFUL, 512, 0x80000000000000UL )>]
    member _.CalcBlockCount64_001 ( bc : uint64 ) ( bs : int ) ( exp : uint64 ) =
        let b = if bs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let r = Functions.CalcBlockCount64 bc b
        Assert.StrictEqual( blkcnt_me.ofUInt64 exp, r )

    [<Theory>]
    [<InlineData( 0u, 512, 0u )>]
    [<InlineData( 511u, 512, 1u )>]
    [<InlineData( 512u, 512, 1u )>]
    [<InlineData( 513u, 512, 2u )>]
    [<InlineData( 4095u, 4096, 1u )>]
    [<InlineData( 4096u, 4096, 1u )>]
    [<InlineData( 4097u, 4096, 2u )>]
    [<InlineData( 0xFFFFFFFFu, 512, 0x800000u )>]
    member _.CalcBlockCount32_001 ( bc : uint32 ) ( bs : int ) ( exp : uint32 ) =
        let b = if bs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let r = Functions.CalcBlockCount32 bc b
        Assert.StrictEqual( blkcnt_me.ofUInt32 exp, r )

    [<Theory>]
    [<InlineData( 0us, 512, 0us )>]
    [<InlineData( 511us, 512, 1us )>]
    [<InlineData( 512us, 512, 1us )>]
    [<InlineData( 513us, 512, 2us )>]
    [<InlineData( 4095us, 4096, 1us )>]
    [<InlineData( 4096us, 4096, 1us )>]
    [<InlineData( 4097us, 4096, 2us )>]
    [<InlineData( 0xFFFFus, 512, 0x80us )>]
    member _.CalcBlockCount16_001 ( bc : uint16 ) ( bs : int ) ( exp : uint16 ) =
        let b = if bs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let r = Functions.CalcBlockCount16 bc b
        Assert.StrictEqual( blkcnt_me.ofUInt16 exp, r )

    [<Theory>]
    [<InlineData( 0uy, 512, 0uy )>]
    [<InlineData( 1uy, 512, 1uy )>]
    [<InlineData( 0xFFuy, 512, 0x1uy )>]
    [<InlineData( 1uy, 4096, 1uy )>]
    [<InlineData( 0xFFuy, 4096, 0x1uy )>]
    member _.CalcBlockCount8_001 ( bc : uint8 ) ( bs : int ) ( exp : uint8 ) =
        let b = if bs = 512 then Blocksize.BS_512 else Blocksize.BS_4096
        let r = Functions.CalcBlockCount8 bc b
        Assert.StrictEqual( blkcnt_me.ofUInt8 exp, r )

    [<Fact>]
    member _.CheckBitflag_001() =
        Assert.False( Functions.CheckBitflag 0x00uy 0x01uy )

    [<Fact>]
    member _.CheckBitflag_002() =
        Assert.True( Functions.CheckBitflag 0x22uy 0x02uy )

    [<Fact>]
    member _.SetBitflag_001() =
        Assert.True( ( Functions.SetBitflag true 0xF1uy ) = 0xF1uy )

    [<Fact>]
    member _.SetBitflag_002() =
        Assert.True( ( Functions.SetBitflag false 0x1Fuy ) = 0x00uy )

    [<Theory>]
    [<InlineData( 0x00, 2UL, 6UL, true,  0x3C )>]
    [<InlineData( 0xFF, 2UL, 6UL, false, 0xC3 )>]
    [<InlineData( 0x00, 0UL, 8UL, true,  0xFF )>]
    [<InlineData( 0xFF, 0UL, 8UL, false, 0x00 )>]
    [<InlineData( 0x00, 0UL, 1UL, true,  0x01 )>]
    [<InlineData( 0x00, 7UL, 8UL, true,  0x80 )>]
    [<InlineData( 0xFF, 7UL, 8UL, false, 0x7F )>]
    [<InlineData( 0x00, 3UL, 3UL, true,  0x00 )>]
    [<InlineData( 0x00, 0UL, 0UL, true,  0x00 )>]
    member _.SetBitflagArrayLimit_001( vv : byte ) ( s : uint64 ) ( e : uint64 ) ( f : bool ) ( rexp : byte ) =
        let v = [| vv |]
        Functions.SetBitflagArrayLimit v 1 s e f
        Assert.True(( [| rexp |] = v ))

    static member m_SetBitflagArrayLimit_002_data : obj[][]  = [|
        [|
            [| 0xA5uy; 0xA5uy; 0xA5uy; 0xA5uy; |];
            4UL;  21UL; true;
            [| 0xF5uy; 0xFFuy; 0xBFuy; 0xA5uy; |];
        |];
        [|
            [| 0xA5uy; 0xA5uy; 0xA5uy; 0xA5uy; |];
            4UL;  21UL; false;
            [| 0x05uy; 0x00uy; 0xA0uy; 0xA5uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; 0x00uy; |];
            0UL;  16UL; true;
            [| 0xFFuy; 0xFFuy; 0x00uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; 0x00uy; |];
            8UL;  16UL; true;
            [| 0x00uy; 0xFFuy; 0x00uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; |];
            7UL;  9UL;  true;
            [| 0x80uy; 0x01uy; |];
        |];
        [|
            [| 0xFFuy; 0xFFuy; |];
            10UL; 2UL;  false;
            [| 0x03uy; 0xFCuy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; |];
            8UL;  8UL;  true;
            [| 0x00uy; 0x00uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; |];
            8UL;  7UL;  true;
            [| 0x80uy; 0x00uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; |];
            15UL; 16UL; true;
            [| 0x00uy; 0x80uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; |];
            15UL; 17UL; true;
            [| 0x00uy; 0x80uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; |];
            16UL; 17UL; true;
            [| 0x00uy; 0x00uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; |];
            17UL; 17UL; true;
            [| 0x00uy; 0x00uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; |];
            0xFFFFFFFFFFFFFFFEUL; 0xFFFFFFFFFFFFFFFFUL; true;
            [| 0x00uy; 0x00uy; |];
        |];
    |]

    [<Theory>]
    [<MemberData( "m_SetBitflagArrayLimit_002_data" )>]
    member _.SetBitflagArrayLimit_002 ( v : byte[] ) ( s : uint64 ) ( e : uint64 ) ( f : bool ) ( expv : byte[] ) =
        Functions.SetBitflagArrayLimit v v.Length s e f
        Assert.True(( expv = v ))

    static member m_SetBitflagArrayLimit_003_data : obj[][]  = [|
        [|
            [| 0x00uy; 0x00uy; 0x00uy; 0x5Auy; |];
            3; 0UL;  24UL; true;
            [| 0xFFuy; 0xFFuy; 0xFFuy; 0x5Auy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
            5; 0UL;  40UL; true;
            [| 0xFFuy; 0xFFuy; 0xFFuy; 0xFFuy; |];
        |];
        [|
            [| 0xA5uy; 0xA5uy; 0xA5uy; 0xA5uy; |];
            0; 0UL;  40UL; true;
            [| 0xA5uy; 0xA5uy; 0xA5uy; 0xA5uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
            -1; 0UL;  40UL; true;
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
            0x7FFFFFFF; 8UL;  40UL; true;
            [| 0x00uy; 0xFFuy; 0xFFuy; 0xFFuy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
            0x80000000; 8UL;  40UL; true;
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
        |];
    |]

    [<Theory>]
    [<MemberData( "m_SetBitflagArrayLimit_003_data" )>]
    member _.SetBitflagArrayLimit_003 ( v : byte[] ) ( arlen : int ) ( s : uint64 ) ( e : uint64 ) ( f : bool ) ( expv : byte[] ) =
        Functions.SetBitflagArrayLimit v arlen s e f
        Assert.True(( expv = v ))

    static member m_SetBitflagArray_001_data : obj[][]  = [|
        [|
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
            8UL;  16UL; true;
            [| 0x00uy; 0xFFuy; 0x00uy; 0x00uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
            8UL;  40UL; true;
            [| 0x00uy; 0xFFuy; 0xFFuy; 0xFFuy; |];
        |];
    |]

    [<Theory>]
    [<MemberData( "m_SetBitflagArray_001_data" )>]
    member _.SetBitflagArray_001 ( v : byte[] ) ( s : uint64 ) ( e : uint64 ) ( f : bool ) ( expv : byte[] ) =
        Functions.SetBitflagArray v s e f
        Assert.True(( expv = v ))

    static member m_SetBitflagPooledBuffer_001 : obj[][]  = [|
        [|
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
            8UL;  16UL; true;
            [| 0x00uy; 0xFFuy; 0x00uy; 0x00uy; |];
        |];
        [|
            [| 0x00uy; 0x00uy; 0x00uy; 0x00uy; |];
            8UL;  40UL; true;
            [| 0x00uy; 0xFFuy; 0xFFuy; 0xFFuy; |];
        |];
    |]

    [<Theory>]
    [<MemberData( "m_SetBitflagPooledBuffer_001" )>]
    member _.SetBitflagPooledBuffer_001 ( v : byte[] ) ( s : uint64 ) ( e : uint64 ) ( f : bool ) ( expv : byte[] ) =
        let p = PooledBuffer.Rent v
        Functions.SetBitflagPooledBuffer p s e f
        Assert.True(( expv = p.Array.[ 0 .. v.Length - 1 ] ))

    [<Fact>]
    member _.CompareStringHeader_001() =
        Assert.True( Functions.CompareStringHeader "aaa" "aaabbb" = 0 )

    [<Fact>]
    member _.CompareStringHeader_002() =
        Assert.True( Functions.CompareStringHeader "aaabbb" "aaa" = 0 )

    [<Fact>]
    member _.CompareStringHeader_003() =
        Assert.True( Functions.CompareStringHeader "BBBbbb" "aaa" < 0 )

    [<Fact>]
    member _.CompareStringHeader_004() =
        Assert.True( Functions.CompareStringHeader "AAAbbb" "XXX" < 0 )

    [<Fact>]
    member _.SplitByteArray_001() =
        Assert.True( ( Functions.SplitByteArray 0uy [| 1uy; 2uy; 0uy; 3uy; 4uy; 0uy; 9uy |] ) = [[|1uy; 2uy|]; [|3uy; 4uy|]; [|9uy|]] );

    [<Fact>]
    member _.SplitByteArray_002() =
        Assert.True( ( Functions.SplitByteArray 0uy [| 0uy; 2uy; 0uy; 0uy; 4uy; 0uy; 9uy; 0uy |] ) = [Array.empty; [|2uy|]; Array.empty; [|4uy|]; [|9uy|]; Array.empty] );

    [<Fact>]
    member _.SplitByteArray_003() =
        Assert.True( ( Functions.SplitByteArray 0uy Array.empty ) = [Array.empty] );

    [<Fact>]
    member _.CompareOptValueWithDefault_001() =
        Assert.True ( ( Functions.CompareOptValueWithDefault true 1 ( Some 1 ) ) )

    [<Fact>]
    member _.CompareOptValueWithDefault_002() =
        Assert.False( ( Functions.CompareOptValueWithDefault true 1 ( Some 2 ) ) )

    [<Fact>]
    member _.CompareOptValueWithDefault_003() =
        Assert.False( ( Functions.CompareOptValueWithDefault false 1 None ) )

    [<Fact>]
    member _.CompareOptValueWithDefault_004() =
        Assert.True( ( Functions.CompareOptValueWithDefault true 1 None ) )

    [<Fact>]
    member _.CompareOptValue_001() =
        Assert.True( ( Functions.CompareOptValue 1 ( Some 1 ) ) )

    [<Fact>]
    member _.CompareOptValue_002() =
        Assert.False( ( Functions.CompareOptValue 1 ( Some 2 ) ) )

    [<Fact>]
    member _.CompareOptValue_003() =
        Assert.False( ( Functions.CompareOptValue 1 None ) )

    [<Fact>]
    member _.TruncateSeq_uint32_001() =
        let s = seq{ 1; 2; 3; 4; 5; 6; 7; 8 }
        let ex = seq{ 1; 2; 3; 4; 5; }
        let r = Functions.TruncateSeq_uint32 5u s
        Assert.True( Seq.toArray ex = Seq.toArray r )

    [<Fact>]
    member _.TruncateSeq_uint32_002() =
        let s = seq{ 1; 2; 3; 4; 5; 6; 7; 8 }
        let ex : int32 seq = Seq.empty
        let r = Functions.TruncateSeq_uint32 0u s
        Assert.True( Seq.toArray ex = Seq.toArray r )

    [<Fact>]
    member _.TruncateSeq_uint32_003() =
        let s = seq{ 1; 2; 3; 4; 5; 6; 7; 8 }
        let ex = seq{ 1; 2; 3; 4; 5; 6; 7; 8 }
        let r = Functions.TruncateSeq_uint32 10u s
        Assert.True( Seq.toArray ex = Seq.toArray r )

    [<Fact>]
    member _.TruncateSeq_uint32_004() =
        let s = seq{ 1; 2; 3; 4; 5; 6; 7; 8 }
        let ex = seq{ 1; 2; 3; 4; 5; 6; 7; 8 }
        let r = Functions.TruncateSeq_uint32 8u s
        Assert.True( Seq.toArray ex = Seq.toArray r )

    [<Fact>]
    member _.TruncateSeq_uint32_005() =
        let s : int32 seq = Seq.empty
        let ex : int32 seq = Seq.empty
        let r = Functions.TruncateSeq_uint32 5u s
        Assert.True( Seq.toArray ex = Seq.toArray r )

    [<Fact>]
    member _.TruncateSeq_uint32_006() =
        let s : int32 seq = Seq.empty
        let ex : int32 seq = Seq.empty
        let r = Functions.TruncateSeq_uint32 0u s
        Assert.True( Seq.toArray ex = Seq.toArray r )

    [<Fact>]
    member _.AppendPathName_001() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "c:%ca%cb" c c
        let i2 = "abc"
        let o = sprintf "c:%ca%cb%cabc" c c c
        Assert.True( Functions.AppendPathName i1 i2 = o )

    [<Fact>]
    member _.AppendPathName_002() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = "c:/a/b"
        let i2 = "abc"
        let o = sprintf "c:%ca%cb%cabc" c c c
        let r = Functions.AppendPathName i1 i2
        Assert.True(( r = o ))

    [<Fact>]
    member _.AppendPathName_003() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "c:%ca%cb%c" c c c
        let i2 = "abc"
        let o = sprintf "c:%ca%cb%cabc" c c c
        Assert.True( Functions.AppendPathName i1 i2 = o )

    [<Fact>]
    member _.AppendPathName_004() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = "c:/a/b/"
        let i2 = "abc"
        let o = sprintf "c:%ca%cb%cabc" c c c
        Assert.True( Functions.AppendPathName i1 i2 = o )

    [<Fact>]
    member _.AppendPathName_005() =
        let i1 = ""
        let i2 = "abc"
        let o = "abc"
        Assert.True( Functions.AppendPathName i1 i2 = o )

    [<Fact>]
    member _.AppendPathName_006() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = ""
        let i2 = ""
        let o = ""
        Assert.True( Functions.AppendPathName i1 i2 = o )

    [<Fact>]
    member _.AppendPathName_007() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "%caaa%cbbb" c c
        let i2 = sprintf "ccc%cddd" c
        let o = sprintf "%caaa%cbbb%cccc%cddd" c c c c
        Assert.True( Functions.AppendPathName i1 i2 = o )

    [<Fact>]
    member _.AppendPathName_008() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "aaa%cbbb" c
        let i2 = sprintf "ccc%cddd" c
        let o = sprintf "aaa%cbbb%cccc%cddd" c c c
        Assert.True( Functions.AppendPathName i1 i2 = o )

    [<Fact>]
    member _.AppendPathName_009() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "aaa%cbbb%c..%cccc" c c c
        let i2 = sprintf "ccc%cddd%c.%c%c" c c c c
        let o = sprintf "aaa%cccc%cccc%cddd%c" c c c c
        Assert.True( Functions.AppendPathName i1 i2 = o )

    [<Fact>]
    member _.GetParentName_001() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "c:%caaa%cbbb" c c
        let o = sprintf "c:%caaa" c
        Assert.True( Functions.GetParentName i1 = o )

    [<Fact>]
    member _.GetParentName_002() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "c:%caaa%cbbb%c" c c c
        let o = sprintf "c:%caaa" c
        Assert.True( Functions.GetParentName i1 = o )

    [<Fact>]
    member _.GetParentName_003() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "c:%caaa%cbbb%c." c c c
        let o = sprintf "c:%caaa" c
        Assert.True( Functions.GetParentName i1 = o )

    [<Fact>]
    member _.GetParentName_004() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "%caaa%cbbb%ceee" c c c
        let o = sprintf "%caaa%cbbb" c c
        Assert.True( Functions.GetParentName i1 = o )

    [<Fact>]
    member _.GetParentName_005() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "%caaa%cbbb%ceee%c..%c..%c..%c" c c c c c c c
        let o = sprintf "%c" c
        Assert.True( Functions.GetParentName i1 = o )

    [<Fact>]
    member _.GetParentName_006() =
        Assert.SkipWhen( Environment.OSVersion.Platform = PlatformID.Unix, "Windows only" )
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "D:%caaa%cbbb%ceee%c..%c..%c..%c" c c c c c c c
        let o = sprintf "D:%c" c
        Assert.True( Functions.GetParentName i1 = o )

    [<Fact>]
    member _.GetParentName_007() =
        let i1 = "aaa"
        let o = ""
        Assert.True( Functions.GetParentName i1 = o )

    [<Fact>]
    member _.GetParentName_008() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "aaa%cbbb" c
        let o = "aaa"
        Assert.True( Functions.GetParentName i1 = o )

    [<Fact>]
    member _.GetParentName_009() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = ""
        let o = ""
        Assert.True( Functions.GetParentName i1 = o )

    [<Fact>]
    member _.OptimizePathName_001() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "C:%caaa%c%cbbb%c.%cccc%c.." c c c c c c
        let o = sprintf "C:%caaa%cbbb" c c
        Assert.True( Functions.OptimizePathName i1 = o )

    [<Fact>]
    member _.OptimizePathName_002() =
        Assert.SkipWhen( Environment.OSVersion.Platform = PlatformID.Unix, "Windows only" )
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "C:%caaa%c..%cbbb%cccc%c..%c..%c..%c.." c c c c c c c c
        let o = sprintf "C:%c" c
        Assert.True( Functions.OptimizePathName i1 = o )

    [<Fact>]
    member _.OptimizePathName_003() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "%caaa%c..%cbbb%cccc%c..%c..%c..%c.." c c c c c c c c
        let o = sprintf "%c" c
        Assert.True( Functions.OptimizePathName i1 = o )

    [<Fact>]
    member _.OptimizePathName_004() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "aaa%c%cbbb%c.%cccc%c.." c c c c c
        let o = sprintf "aaa%cbbb" c
        Assert.True( Functions.OptimizePathName i1 = o )

    [<Fact>]
    member _.OptimizePathName_005() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "aaa%c..%cbbb%cccc%c..%c..%c..%c.." c c c c c c c
        let o = ""
        Assert.True( Functions.OptimizePathName i1 = o )

    [<Fact>]
    member _.OptimizePathName_006() =
        let i1 = "aaa"
        let o = "aaa"
        Assert.True( Functions.OptimizePathName i1 = o )

    [<Fact>]
    member _.OptimizePathName_007() =
        let i1 = ""
        let o = ""
        Assert.True( Functions.OptimizePathName i1 = o )

    [<Fact>]
    member _.OptimizePathName_008() =
        let c = System.IO.Path.DirectorySeparatorChar
        let i1 = sprintf "aaa%c..%c..%cbbb%ceee" c c c c
        let o = sprintf "bbb%ceee" c
        Assert.True( Functions.OptimizePathName i1 = o )

    [<Fact>]
    member _.RetryAsync1_001() =
        let mutable cnt = 0
        let f() = Task.FromResult( Ok( 0 ) )
        let e ( _ : Exception ) : bool =
            cnt <- cnt + 1
            true

        let r = Functions.RetryAsync1 f e
        Assert.True(( r.Result = Ok( 0 ) ))
        Assert.True(( cnt = 0 ))

    [<Fact>]
    member _.RetryAsync1_002() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 1 then
                return Error( "" )
            else
                return Ok( 1 )
        }
        let e ( _ : Exception ) : bool =
            cnt2 <- cnt2 + 1
            true

        let r = Functions.RetryAsync1 f e
        Assert.True(( r.Result = Ok( 1 ) ))
        Assert.True(( cnt1 = 2 ))
        Assert.True(( cnt2 = 0 ))

    [<Fact>]
    member _.RetryAsync1_003() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 9 then
                return Error( "" )
            else
                return Ok( "abc" )
        }
        let e ( _ : Exception ) : bool =
            cnt2 <- cnt2 + 1
            true

        let r = Functions.RetryAsync1 f e
        Assert.True(( r.Result = Ok( "abc" ) ))
        Assert.True(( cnt1 = 10 ))
        Assert.True(( cnt2 = 0 ))

    [<Fact>]
    member _.RetryAsync1_004() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 10 then
                return Error( "" )
            else
                return Ok()
        }
        let e ( _ : Exception ) : bool =
            cnt2 <- cnt2 + 1
            true

        let r = Functions.RetryAsync1 f e
        Assert.True(( r.Result = Error("") ))
        Assert.True(( cnt1 = 10 ))
        Assert.True(( cnt2 = 0 ))

    [<Fact>]
    member _.RetryAsync1_005() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 1 then
                raise <| IOException("aaa")
            return Ok()
        }
        let e ( ar : Exception ) : bool =
            cnt2 <- cnt2 + 1
            match ar with
            | :? IOException ->
                true
            | _ ->
                Assert.Fail __LINE__
                true

        let r = Functions.RetryAsync1 f e
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( x ) -> Assert.True(( x = "aaa" ))
        Assert.True(( cnt1 = 1 ))
        Assert.True(( cnt2 = 1 ))

    [<Fact>]
    member _.RetryAsync1_006() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 1 then
                raise <| IOException("aaa")
            return Ok()
        }
        let e ( ar : Exception ) : bool =
            cnt2 <- cnt2 + 1
            match ar with
            | :? IOException ->
                false
            | _ ->
                Assert.Fail __LINE__
                false

        let r = Functions.RetryAsync1 f e
        match r.Result with
        | Ok( _ ) -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        Assert.True(( cnt1 = 2 ))
        Assert.True(( cnt2 = 1 ))

    [<Fact>]
    member _.RetryAsync1_007() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 9 then
                raise <| IOException("aaa")
            return Ok()
        }
        let e ( ar : Exception ) : bool =
            cnt2 <- cnt2 + 1
            match ar with
            | :? IOException ->
                false
            | _ ->
                Assert.Fail __LINE__
                false

        let r = Functions.RetryAsync1 f e
        match r.Result with
        | Ok( _ ) -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        Assert.True(( cnt1 = 10 ))
        Assert.True(( cnt2 = 9 ))

    [<Fact>]
    member _.RetryAsync1_008() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 10 then
                raise <| IOException("aaa")
            return Ok()
        }
        let e ( ar : Exception ) : bool =
            cnt2 <- cnt2 + 1
            match ar with
            | :? IOException ->
                false
            | _ ->
                Assert.Fail __LINE__
                false

        let r = Functions.RetryAsync1 f e
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( x ) -> Assert.True(( x = "aaa" ))
        Assert.True(( cnt1 = 10 ))
        Assert.True(( cnt2 = 9 ))

    [<Fact>]
    member _.RetryAsync2_001() =
        let mutable cnt = 0
        let f() = Task.FromResult( 0 )
        let e ( _ : Exception ) : bool =
            cnt <- cnt + 1
            true

        let r = Functions.RetryAsync2 f e
        Assert.True(( r.Result = Ok( 0 ) ))
        Assert.True(( cnt = 0 ))

    [<Fact>]
    member _.RetryAsync2_002() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 1 then
                raise <| IOException("aaa")
            return "abc"
        }
        let e ( ar : Exception ) : bool =
            cnt2 <- cnt2 + 1
            match ar with
            | :? IOException ->
                true
            | _ ->
                Assert.Fail __LINE__
                true

        let r = Functions.RetryAsync2 f e
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( x ) -> Assert.True(( x = "aaa" ))
        Assert.True(( cnt1 = 1 ))
        Assert.True(( cnt2 = 1 ))

    [<Fact>]
    member _.RetryAsync3_003() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 1 then
                raise <| IOException("aaa")
            return "abc"
        }
        let e ( ar : Exception ) : bool =
            cnt2 <- cnt2 + 1
            match ar with
            | :? IOException ->
                false
            | _ ->
                Assert.Fail __LINE__
                false

        let r = Functions.RetryAsync2 f e
        match r.Result with
        | Ok( x ) -> Assert.True(( x = "abc" ))
        | Error( _ ) -> Assert.Fail __LINE__
        Assert.True(( cnt1 = 2 ))
        Assert.True(( cnt2 = 1 ))

    [<Fact>]
    member _.RetryAsync2_004() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 9 then
                raise <| IOException("aaa")
        }
        let e ( ar : Exception ) : bool =
            cnt2 <- cnt2 + 1
            match ar with
            | :? IOException ->
                false
            | _ ->
                Assert.Fail __LINE__
                false

        let r = Functions.RetryAsync2 f e
        match r.Result with
        | Ok( x ) -> Assert.True(( x = () ))
        | Error( _ ) -> Assert.Fail __LINE__
        Assert.True(( cnt1 = 10 ))
        Assert.True(( cnt2 = 9 ))

    [<Fact>]
    member _.RetryAsync2_005() =
        let mutable cnt1 = 0
        let mutable cnt2 = 0
        let f() = task {
            cnt1 <- cnt1 + 1
            if cnt1 <= 10 then
                raise <| IOException("aaa")
        }
        let e ( ar : Exception ) : bool =
            cnt2 <- cnt2 + 1
            match ar with
            | :? IOException ->
                false
            | _ ->
                Assert.Fail __LINE__
                false

        let r = Functions.RetryAsync2 f e
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( x ) -> Assert.True(( x = "aaa" ))
        Assert.True(( cnt1 = 10 ))
        Assert.True(( cnt2 = 9 ))

    [<Fact>]
    member _.GetOkValue_001() =
        Assert.True(( Functions.GetOkValue 1 ( Ok 0 ) = 0 ))

    [<Fact>]
    member _.GetOkValue_002() =
        Assert.True(( Functions.GetOkValue 1 ( Error 0 ) = 1 ))

    [<Fact>]
    member _.GetErrorValue_001() =
        Assert.True(( Functions.GetErrorValue 1 ( Ok 0 ) = 1 ))

    [<Fact>]
    member _.GetErrorValue_002() =
        Assert.True(( Functions.GetErrorValue 1 ( Error 0 ) = 0 ))

    [<Fact>]
    member _.CreateDirectoryAsync_001() =
        let dname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_CreateDirectoryAsync_001"
        GlbFunc.DeleteDir dname
        let r = Functions.CreateDirectoryAsync dname
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        Directory.Delete dname

    [<Fact>]
    member _.CreateDirectoryAsync_002() =
        let dname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_CreateDirectoryAsync_002"
        File.WriteAllText( dname, "" )
        let r = Functions.CreateDirectoryAsync dname
        match r.Result with
        | Ok() -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        File.Delete dname

    [<Fact>]
    member _.CreateDirectoryAsync_003() =
        let dname = ( Path.GetTempPath() ) + string( Path.PathSeparator ) + ( String.replicate 65535 "a" )
        let st = Environment.TickCount
        let r = Functions.CreateDirectoryAsync dname
        let et = Environment.TickCount
        match r.Result with
        | Ok() -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        Assert.True(( et - st < 90 ))

    [<Fact>]
    member _.DeleteDirectoryAsync_001() =
        let dname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_DeleteDirectoryAsync_001"
        GlbFunc.DeleteDir dname
        let r = Functions.DeleteDirectoryAsync dname
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__

    [<Fact>]
    member _.DeleteDirectoryAsync_002() =
        let dname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_DeleteDirectoryAsync_002"
        Directory.CreateDirectory dname |> ignore
        let r = Functions.DeleteDirectoryAsync dname
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__

    [<Fact>]
    member _.DeleteDirectoryAsync_003() =
        let dname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_DeleteDirectoryAsync_003"
        File.WriteAllText( dname, "" )
        let r = Functions.DeleteDirectoryAsync dname
        match r.Result with
        | Ok() -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        File.Delete dname

    [<Fact>]
    member _.DeleteDirectoryAsync_004() =
        let dname = ( Path.GetTempPath() ) + string( Path.PathSeparator ) + ( String.replicate 65535 "a" )
        let r = Functions.DeleteDirectoryAsync dname
        match r.Result with
        | Ok() -> Assert.Fail __LINE__
        | Error( _ ) -> ()

    [<Fact>]
    member _.DeleteDirectoryAsync_005() =
        let r = Functions.DeleteDirectoryAsync ""
        match r.Result with
        | Ok() -> Assert.Fail __LINE__
        | Error( _ ) -> ()

    [<Fact>]
    member _.DeleteDirectoryAsync_006() =
        let r = Functions.DeleteDirectoryAsync ( String.replicate 32769 "a" )
        match r.Result with
        | Ok() -> Assert.Fail __LINE__
        | Error( _ ) -> ()


    [<Fact>]
    member _.DeleteDirectoryRecursvelyAsync_001() =
        let dname = Functions.AppendPathName ( Path.GetTempPath() ) "DeleteDirectoryRecursvelyAsync_001"
        GlbFunc.DeleteDir dname
        let r = Functions.DeleteDirectoryRecursvelyAsync dname
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__

    [<Fact>]
    member _.DeleteDirectoryRecursvelyAsync_002() =
        let dname = Functions.AppendPathName ( Path.GetTempPath() ) "DeleteDirectoryRecursvelyAsync_002"
        Directory.CreateDirectory dname |> ignore
        let r = Functions.DeleteDirectoryRecursvelyAsync dname
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        GlbFunc.DeleteDir dname

    [<Fact>]
    member _.DeleteDirectoryRecursvelyAsync_003() =
        let r = Functions.DeleteDirectoryRecursvelyAsync ""
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__

    [<Fact>]
    member _.DeleteDirectoryRecursvelyAsync_004() =
        let r = Functions.DeleteDirectoryRecursvelyAsync ( String.replicate 32769 "a" )
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__

    [<Fact>]
    member _.DeleteDirectoryRecursvelyAsync_005() =
        let dname = Functions.AppendPathName ( Path.GetTempPath() ) "DeleteDirectoryRecursvelyAsync_003"
        File.WriteAllText( dname, "a" )
        let r = Functions.DeleteDirectoryRecursvelyAsync dname
        match r.Result with
        | Ok() -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        Assert.True( File.Exists dname )
        File.Delete dname

    [<Fact>]
    member _.DeleteDirectoryRecursvelyAsync_006() =
        let dname = Functions.AppendPathName ( Path.GetTempPath() ) "DeleteDirectoryRecursvelyAsync_005"
        let d1 = Functions.AppendPathName dname "a"
        let d1_1 = Functions.AppendPathName d1 "a01"
        let d1_2 = Functions.AppendPathName d1 "a02"
        let d1_3 = Functions.AppendPathName d1 "a03"
        let f1_1_1 = Functions.AppendPathName d1_1 "a01_01"
        let f1_1_2 = Functions.AppendPathName d1_1 "a01_02"
        let f1_1_3 = Functions.AppendPathName d1_1 "a01_03"
        let f1_2_1 = Functions.AppendPathName d1_2 "a02_01"
        let f1_2_2 = Functions.AppendPathName d1_2 "a02_02"
        let f1_2_3 = Functions.AppendPathName d1_2 "a02_03"
        let f1_3_1 = Functions.AppendPathName d1_3 "a03_01"
        let f1_3_2 = Functions.AppendPathName d1_3 "a03_02"
        let f1_3_3 = Functions.AppendPathName d1_3 "a03_03"
        Directory.CreateDirectory dname |> ignore
        Directory.CreateDirectory d1 |> ignore
        Directory.CreateDirectory d1 |> ignore
        Directory.CreateDirectory d1_1 |> ignore
        Directory.CreateDirectory d1_2 |> ignore
        Directory.CreateDirectory d1_3 |> ignore
        File.WriteAllText( f1_1_1, "a" )
        File.WriteAllText( f1_1_2, "a" )
        File.WriteAllText( f1_1_3, "a" )
        File.WriteAllText( f1_2_1, "a" )
        File.WriteAllText( f1_2_2, "a" )
        File.WriteAllText( f1_2_3, "a" )
        File.WriteAllText( f1_3_1, "a" )
        File.WriteAllText( f1_3_2, "a" )
        File.WriteAllText( f1_3_3, "a" )

        let r = Functions.DeleteDirectoryRecursvelyAsync dname
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        Assert.False( Directory.Exists dname )


    [<Fact>]
    member _.ReadAllBytesAsync_001() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_ReadAllBytesAsync_001"
        let tdata = [| 0uy; 1uy; 2uy; 3uy; |]
        File.WriteAllBytes( fname, tdata )
        let r = Functions.ReadAllBytesAsync fname
        match r.Result with
        | Ok( v ) -> Assert.True(( v = tdata ))
        | Error( _ ) -> Assert.Fail __LINE__
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.ReadAllBytesAsync_002() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_ReadAllBytesAsync_002"
        let r = Functions.ReadAllBytesAsync fname
        match r.Result with
        | Ok( v ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()

    [<Fact>]
    member _.ReadAllBytesAsync_003() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_ReadAllBytesAsync_003"
        let s = File.OpenWrite fname
        let r = Functions.ReadAllBytesAsync fname
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        s.Close()
        s.Dispose()
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.ReadAllBytesAsync_004() =
        let fname = ( Path.GetTempPath() ) + string( Path.PathSeparator ) + ( String.replicate 65535 "a" )
        let r = Functions.ReadAllBytesAsync fname
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        File.OpenWrite

    [<Fact>]
    member _.ReadAllTextAsync_001() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_ReadAllTextAsync_001"
        let tdata = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
        File.WriteAllText( fname, tdata )
        let r = Functions.ReadAllTextAsync fname
        match r.Result with
        | Ok( v ) -> Assert.True(( v = tdata ))
        | Error( _ ) -> Assert.Fail __LINE__
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.ReadAllTextAsync_002() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_ReadAllTextAsync_002"
        let r = Functions.ReadAllTextAsync fname
        match r.Result with
        | Ok( v ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()

    [<Fact>]
    member _.ReadAllTextAsync_003() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_ReadAllTextAsync_003"
        let s = File.OpenWrite fname
        let r = Functions.ReadAllTextAsync fname
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        s.Close()
        s.Dispose()
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.ReadAllTextAsync_004() =
        let fname = ( Path.GetTempPath() ) + string( Path.PathSeparator ) + ( String.replicate 65535 "a" )
        let r = Functions.ReadAllTextAsync fname
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        File.OpenWrite

    [<Fact>]
    member _.WriteAllBytesAsync_001() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_WriteAllBytesAsync_001"
        let tdata = [| 0uy; 1uy; 2uy; 3uy; |]
        let r = Functions.WriteAllBytesAsync fname tdata
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        let wb = File.ReadAllBytes( fname )
        Assert.True(( wb = tdata ))
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.WriteAllBytesAsync_002() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_WriteAllBytesAsync_002"
        let tdata = [| 99uy; 99uy; 99uy; 99uy; |]
        File.WriteAllBytes( fname, [| 0uy .. 255uy |] )
        let r = Functions.WriteAllBytesAsync fname tdata
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        let wb = File.ReadAllBytes( fname )
        Assert.True(( wb = tdata ))
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.WriteAllBytesAsync_003() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_WriteAllBytesAsync_003"
        let tdata = [| 99uy; 99uy; 99uy; 99uy; |]
        let s = File.OpenWrite fname
        let r = Functions.WriteAllBytesAsync fname tdata
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        s.Close()
        s.Dispose()
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.WriteAllBytesAsync_004() =
        let fname = ( Path.GetTempPath() ) + string( Path.PathSeparator ) + ( String.replicate 65535 "a" )
        let tdata = [| 99uy; 99uy; 99uy; 99uy; |]
        let r = Functions.WriteAllBytesAsync fname tdata
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        File.OpenWrite

    [<Fact>]
    member _.WriteAllTextAsync_001() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_WriteAllTextAsync_001"
        let tdata = "aaabbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
        let r = Functions.WriteAllTextAsync fname tdata
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        let wb = File.ReadAllText( fname )
        Assert.True(( wb = tdata ))
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.WriteAllTextAsync_002() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_WriteAllTextAsync_002"
        let tdata = "aaabbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
        File.WriteAllBytes( fname, [| 0uy .. 255uy |] )
        let r = Functions.WriteAllTextAsync fname tdata
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        let wb = File.ReadAllText( fname )
        Assert.True(( wb = tdata ))
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.WriteAllTextAsync_003() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_WriteAllTextAsync_003"
        let tdata = "aaabbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
        let s = File.OpenWrite fname
        let r = Functions.WriteAllTextAsync fname tdata
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        s.Close()
        s.Dispose()
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.WriteAllTextAsync_004() =
        let fname = ( Path.GetTempPath() ) + string( Path.PathSeparator ) + ( String.replicate 65535 "a" )
        let tdata = "aaabbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
        let r = Functions.WriteAllTextAsync fname tdata
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        File.OpenWrite

    [<Fact>]
    member _.DeleteFileAsync_001() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_DeleteFileAsync_001"
        File.WriteAllText( fname, "aaa" )
        let r = Functions.DeleteFileAsync fname
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.DeleteFileAsync_002() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_DeleteFileAsync_002"
        GlbFunc.DeleteFile fname
        let r = Functions.DeleteFileAsync fname
        match r.Result with
        | Ok() -> ()
        | Error( _ ) -> Assert.Fail __LINE__

    [<Fact>]
    member _.DeleteFileAsync_003() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_DeleteFileAsync_003"
        File.WriteAllText( fname, "aaa" )
        let s = File.OpenWrite fname
        let r = Functions.DeleteFileAsync fname
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        s.Close()
        s.Dispose()
        GlbFunc.DeleteFile fname

    [<Fact>]
    member _.DeleteFileAsync_004() =
        let fname = Functions.AppendPathName ( Path.GetTempPath() ) "Functions_DeleteFileAsync_004"
        Directory.CreateDirectory fname |> ignore
        let r = Functions.DeleteFileAsync fname
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()
        GlbFunc.DeleteDir fname

    [<Fact>]
    member _.DeleteFileAsync_005() =
        let fname = ( Path.GetTempPath() ) + string( Path.PathSeparator ) + ( String.replicate 65535 "a" )
        let r = Functions.DeleteFileAsync fname
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()

    [<Fact>]
    member _.DeleteFileAsync_006() =
        let r = Functions.DeleteFileAsync ""
        match r.Result with
        | Ok( _ ) -> Assert.Fail __LINE__
        | Error( _ ) -> ()

    [<Fact>]
    member _.loopAsyncWithState_001() =
        let f2 ( a : int32 ) = Task.FromResult struct( false, 0 )
        let r = ( Functions.loopAsyncWithState f2 0 ).Result
        Assert.True(( r = 0 ))

    [<Fact>]
    member _.loopAsyncWithState_002() =
        let f2 ( a : int32 ) =
            Task.FromResult( if a = 3 then struct( false, a ) else struct( true, a + 1 ) )
        let r = ( Functions.loopAsyncWithState f2 0 ).Result
        Assert.True(( r = 3 ))

    [<Fact>]
    member _.loopAsyncWithState_003() =
        let f2 ( a : struct {| a1 : int32; a2 : int32 list |} ) =
            Task.FromResult( struct( ( a.a1 < 10 ), struct {| a1 = a.a1 + 1; a2 = a.a1 :: a.a2 |} ) )
        let r = ( Functions.loopAsyncWithState f2 ( struct {| a1 = 0; a2 = [] |} ) ).Result
        Assert.True(( r.a1 = 11 ))
        Assert.True(( r.a2 = [ 10; 9; 8; 7; 6; 5; 4; 3; 2; 1; 0 ] ))

    [<Fact>]
    member _.loopAsyncWithState_004() =
        let f2 ( a : int32, b : int32 ) =
            Task.FromResult struct( ( a < 5 ), ( a + 1, b + 2 ) )
        let r1, r2 = ( Functions.loopAsyncWithState f2 ( 0, 1 ) ).Result
        Assert.True(( r1 = 6 ))
        Assert.True(( r2 = 13 ))

    [<Fact>]
    member _.loopAsyncWithState_005() =
        let f2 ( a : int32 ) =
            task {
                raise <| Exception "abcd"
                return struct( false, 0 )
            }
        try
            let _ = ( Functions.loopAsyncWithState f2 0 ).Result
            Assert.Fail("")
        with
        | _ as x ->
            Assert.True(( x.InnerException.Message = "abcd" ))

    [<Fact>]
    member _.loopAsyncWithState_006() =
        let mutable s = 0
        let f2 ( a : int32 ) =
            task {
                s <- s + 1
                if a = 3 then
                    raise <| Exception "xxxx"
                return struct( true, ( a + 1 ) )
            }
        try
            let _ = ( Functions.loopAsyncWithState f2 0 ).Result
            Assert.Fail("")
        with
        | _ as x ->
            Assert.True(( x.InnerException.Message = "xxxx" ))
        Assert.True(( s = 4 ))

    [<Fact>]
    member _.loopAsync_001() =
        let mutable s : int32 = 0
        let f2 () =
            task {
                s <- s + 1
                return false
            }
        ( Functions.loopAsync f2 ).Wait()
        Assert.True(( s = 1 ))

    [<Fact>]
    member _.loopAsync_002() =
        let mutable s : int32 = 0
        let f2 () =
            task {
                s <- s + 1
                return ( s < 3 )
            }
        ( Functions.loopAsync f2 ).Wait()
        Assert.True(( s = 3 ))

    [<Fact>]
    member _.loopAsync_003() =
        let f2 () =
            task {
                raise <| Exception "abcd"
                return false
            }
        try
            ( Functions.loopAsync f2 ).Wait()
            Assert.Fail __LINE__
        with
        | _ as x ->
            Assert.True(( x.InnerException.Message = "abcd" ))

    [<Fact>]
    member _.loopAsync_004() =
        let mutable s : int32 = 0
        let f2 () =
            task {
                s <- s + 1
                if s = 3 then
                    raise <| Exception "xyz"
                return ( s < 3 )
            }
        try
            ( Functions.loopAsync f2 ).Wait()
            Assert.Fail __LINE__
        with
        | _ as x ->
            Assert.True(( x.InnerException.Message = "xyz" ))
        Assert.True(( s = 3 ))

    [<Fact>]
    member _.RunTaskSynchronously_001() =
        let t : Task<int32> = Task.FromResult 99
        let a = Functions.RunTaskSynchronously t
        Assert.True(( a = 99 ))

    [<Fact>]
    member _.RunTaskSynchronously_002() =
        let t : Task<int32> =
            task {
                raise <| IOException "abc"
                return 99
            }
        try
            Functions.RunTaskSynchronously t
            |> ignore
            Assert.Fail __LINE__
        with
        | :? IOException as x ->
            Assert.True(( x.Message = "abc" ))

    [<Fact>]
    member _.RunTaskSynchronously_003() =
        let mutable s2 = 0
        let t : Task =
            task {
                do! Task.Delay 10
                s2 <- 1
            }
        Functions.RunTaskSynchronously t
        Assert.True(( s2 = 1 ))

    [<Fact>]
    member _.RunTaskSynchronously_004() =
        let t : Task =
            task {
                raise <| IOException "xyz"
            }
        try
            Functions.RunTaskSynchronously t
            Assert.Fail __LINE__
        with
        | :? IOException as x ->
            Assert.True(( x.Message = "xyz" ))
        | _ ->
            Assert.Fail __LINE__

    [<Fact>]
    member _.StartTask_001() =
        let w1 = new SemaphoreSlim( 1 )
        let w2 = new SemaphoreSlim( 1 )
        w1.Wait()
        w2.Wait()
        fun () -> task {
            do! w1.WaitAsync()
            do! Task.Delay 10
            w2.Release() |> ignore
        }
        |> Functions.StartTask
        w1.Release() |> ignore
        w2.Wait()

    [<Fact>]
    member _.StartTask_002() =
        let w1 = new SemaphoreSlim( 1 )
        let w2 = new SemaphoreSlim( 1 )
        w1.Wait()
        w2.Wait()
        fun () -> task {
            do! w1.WaitAsync()
            do! Task.Delay 10
            w2.Release() |> ignore
            return ()
        }
        |> Functions.StartTask
        w1.Release() |> ignore
        w2.Wait()


    [<Fact>]
    member _.ReceiveBytesFromNetwork_001() =
        let s, c = GlbFunc.GetNetConn()
        task {
            let! v = Functions.ReceiveBytesFromNetwork s 0
            Assert.True(( v.Length = 0 ))
        }
        |> Functions.RunTaskSynchronously
        GlbFunc.ClosePorts [| c; s; |]

    [<Fact>]
    member _.ReceiveBytesFromNetwork_002() =
        let s, c = GlbFunc.GetNetConn()
        let ra = new Random()
        let rv = [| 0uy .. 255uy |]
        [|
            fun () -> task {
                let! v = Functions.ReceiveBytesFromNetwork s rv.Length
                Assert.True(( v = rv ))
            };
            fun () -> task {
                c.Write( rv, 0, rv.Length )
                c.Flush()
            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore
        GlbFunc.ClosePorts [| c; s; |]

    [<Fact>]
    member _.ReceiveBytesFromNetwork_003() =
        let s, c = GlbFunc.GetNetConn()
        let ra = new Random()
        let rv = Array.zeroCreate<byte>( 16384 )
        ra.NextBytes rv
        [|
            fun () -> task {
                let! v = Functions.ReceiveBytesFromNetwork s rv.Length
                Assert.True(( v = rv ))
            };
            fun () -> task {
                c.Write( rv, 0, 4096 )
                c.Flush()
                do! Task.Delay 5
                c.Write( rv, 4096, 4096 )
                c.Flush()
                do! Task.Delay 5
                c.Write( rv, 8192, 4096 )
                c.Flush()
                do! Task.Delay 5
                c.Write( rv, 12288, 4096 )
                c.Flush()
            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore
        GlbFunc.ClosePorts [| c; s; |]

    [<Fact>]
    member _.ReceiveBytesFromNetwork_004() =
        let s, c = GlbFunc.GetNetConn()
        let ra = new Random()
        let rv = [| 0uy .. 255uy |]
        [|
            fun () -> task {
                try
                    let! v = Functions.ReceiveBytesFromNetwork s ( rv.Length * 2 )
                    Assert.Fail __LINE__
                with
                | :? IOException as x ->
                    Assert.True(( x.Message.StartsWith "Connection closed." ))
            };
            fun () -> task {
                c.Write( rv, 0, rv.Length - 1 )
                c.Flush()
                c.Close()
                c.Dispose()
            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore
        GlbFunc.ClosePorts [| c; s; |]

    [<Fact>]
    member _.RunTaskInSequencial_001() =
        let mutable s = 0
        let v =
            [|
                for i = 0 to 10 do
                    yield fun () -> task {
                        do! Task.Delay 1
                        Assert.True(( s = i ))
                        s <- s + 1
                        return s
                    };
            |]
            |> Functions.RunTaskInSequencial
            |> Functions.RunTaskSynchronously
        Assert.True(( s = 11 ))
        Assert.True(( v = [| 1 .. 11 |] ))

    [<Fact>]
    member _.RunTaskInSequencial_002() =
        let v =
            Array.empty
            |> Functions.RunTaskInSequencial
            |> Functions.RunTaskSynchronously
        Assert.True(( v = Array.empty ))

    [<Fact>]
    member _.RunTaskInSequencial_003() =
        let mutable s = 0
        try
            [|
                fun () -> task {
                    do! Task.Delay 1
                    s <- 1
                    return 1;
                };
                fun () -> task {
                    do! Task.Delay 1
                    s <- 2
                    return 2;
                };
                fun () -> task {
                    do! Task.Delay 1
                    s <- 3
                    raise <| IOException( "aaa" )
                    return 3;
                };
                fun () -> task {
                    do! Task.Delay 1
                    s <- 4
                    return 4;
                };
            |]
            |> Functions.RunTaskInSequencial
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? IOException as x ->
            Assert.True(( x.Message = "aaa" ))
        Assert.True(( s = 3 ))

    [<Fact>]
    member _.RunTaskInPallalel_001() =
        let mutable s = 0
        let v =
            [|
                for i = 0 to 10 do
                    yield fun () -> task {
                        do! Task.Delay 1
                        let w = Interlocked.Increment( &s )
                        return w
                    };
            |]
            |> Functions.RunTaskInPallalel
            |> Functions.RunTaskSynchronously
        Assert.True(( s = 11 ))
        Assert.True(( ( Array.sort v ) = [| 1 .. 11 |] ))

    [<Fact>]
    member _.RunTaskInPallalel_002() =
        let v =
            Array.empty
            |> Functions.RunTaskInPallalel
            |> Functions.RunTaskSynchronously
        Assert.True(( v = Array.empty ))

    [<Fact>]
    member _.RunTaskInPallalel_003() =
        let w1 = new SemaphoreSlim( 1 )
        let w2 = new SemaphoreSlim( 1 )
        w1.Wait()
        w2.Wait()
        let mutable s1 = 0
        let mutable s2 = 0
        [|
            fun () -> task {
                do! w1.WaitAsync()
                Assert.True(( s1 = 1 ))
                s2 <- 2
                w2.Release() |> ignore
            };
            fun () -> task {
                do! Task.Delay 1
                s1 <- 1
                w1.Release() |> ignore
                do! w2.WaitAsync()
                Assert.True(( s2 = 2 ))
            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore

    [<Fact>]
    member _.RunTaskInPallalel_004() =
        let mutable s = 0
        try
            [|
                fun () -> task {
                    do! Task.Delay 1
                    s <- 3
                    raise <| IOException( "aaa" )
                    return 3;
                };
            |]
            |> Functions.RunTaskInPallalel
            |> Functions.RunTaskSynchronously
            |> ignore
            Assert.Fail __LINE__
        with
        | :? IOException as x ->
            Assert.True(( x.Message = "aaa" ))
        Assert.True(( s = 3 ))

    [<Fact>]
    member _.PairByIndex_001() =
        let v : ( int32 * int32 ) seq [] = Array.empty
        let r = Functions.PairByIndex v fst snd
        Assert.True(( Seq.length r = 0 ))

    [<Fact>]
    member _.PairByIndex_002() =
        let s1 : ( int32 * int32 ) seq = Array.empty
        let v = [| s1 |]
        let r = Functions.PairByIndex v fst snd
        Assert.True(( Seq.length r = 0 ))

    [<Fact>]
    member _.PairByIndex_003() =
        let s1 = seq{ ( 1, 10 ) }
        let v = [| s1 |]
        let r = Functions.PairByIndex v fst snd |> Seq.toArray
        Assert.True(( Seq.length r = 1 ))
        Assert.True(( r.[0] = ( 1, [| Some 10 |] ) ))

    [<Fact>]
    member _.PairByIndex_004() =
        let s1 = seq{ ( 2, 20 ); ( 1, 10 ) }
        let v = [| s1 |]
        let r = Functions.PairByIndex v fst snd |> Seq.toArray
        Assert.True(( Seq.length r = 2 ))
        Assert.True(( r.[0] = ( 1, [| Some 10 |] ) ))
        Assert.True(( r.[1] = ( 2, [| Some 20 |] ) ))

    [<Fact>]
    member _.PairByIndex_005() =
        let s1 = seq{ ( 2, 20 ); ( 1, 10 ) }
        let s2 = seq{ ( 3, -30 ); ( 4, -40 ) }
        let v = [| s1; s2 |]
        let r = Functions.PairByIndex v fst snd |> Seq.toArray
        Assert.True(( Seq.length r = 4 ))
        Assert.True(( r.[0] = ( 1, [| Some 10; None |] ) ))
        Assert.True(( r.[1] = ( 2, [| Some 20; None |] ) ))
        Assert.True(( r.[2] = ( 3, [| None; Some -30  |] ) ))
        Assert.True(( r.[3] = ( 4, [| None; Some -40 |] ) ))

    [<Fact>]
    member _.PairByIndex_006() =
        let s1 = seq{ ( 2, 20 ); ( 1, 10 ); ( 3, 30 ) }
        let s2 = seq{ ( 3, -30 ); ( 4, -40 ); ( 5, -50 ) }
        let s3 = seq{ ( 8, 800 ); ( 2, 200 ); ( 0, 0 ); ( 3, 300 ) }
        let v = [| s1; s2; s3 |]
        let r = Functions.PairByIndex v fst snd |> Seq.toArray
        Assert.True(( Seq.length r = 7 ))
        Assert.True(( r.[0] = ( 0, [| None;    None;     Some 0   |] ) ))
        Assert.True(( r.[1] = ( 1, [| Some 10; None;     None     |] ) ))
        Assert.True(( r.[2] = ( 2, [| Some 20; None;     Some 200 |] ) ))
        Assert.True(( r.[3] = ( 3, [| Some 30; Some -30; Some 300 |] ) ))
        Assert.True(( r.[4] = ( 4, [| None;    Some -40; None     |] ) ))
        Assert.True(( r.[5] = ( 5, [| None;    Some -50; None     |] ) ))
        Assert.True(( r.[6] = ( 8, [| None;    None;     Some 800 |] ) ))

    [<Fact>]
    member _.GenUniqueNumber_001() =
        let v = Array.empty
        let r = Functions.GenUniqueNumber ( (+) 1uy ) 0uy v
        Assert.True(( r = 0uy ))

    [<Fact>]
    member _.GenUniqueNumber_002() =
        let v = [| 0uy; |]
        let r = Functions.GenUniqueNumber ( (+) 1uy ) 0uy v
        Assert.True(( r = 1uy ))

    [<Fact>]
    member _.GenUniqueNumber_003() =
        let v = [| 255uy; |]
        let r = Functions.GenUniqueNumber ( (+) 1uy ) 0uy v
        Assert.True(( r = 0uy ))

    [<Fact>]
    member _.GenUniqueNumber_004() =
        let v = [| 0uy; 254uy; |]
        let r = Functions.GenUniqueNumber ( (+) 1uy ) 0uy v
        Assert.True(( r = 255uy ))

    [<Fact>]
    member _.GenUniqueNumber_005() =
        let v = [| 0uy; 255uy; |]
        let r = Functions.GenUniqueNumber ( (+) 1uy ) 0uy v
        Assert.True(( r = 1uy ))

    [<Fact>]
    member _.GenUniqueNumber_006() =
        let v = [|
            for i = 0uy to 253uy do
                yield i;
            yield 255uy;
        |]
        let r = Functions.GenUniqueNumber ( (+) 1uy ) 0uy v
        Assert.True(( r = 254uy ))

    [<Fact>]
    member _.GenUniqueNumber_007() =
        let v = [| 0uy .. 255uy |];
        let r = Functions.GenUniqueNumber ( (+) 1uy ) 0uy v
        Assert.True(( r = 0uy ))

    [<Theory>]
    [<InlineData( 0UL, 0UL, 0UL, 1UL, true )>]
    [<InlineData( 0UL, 0UL, 10UL, 10UL, true )>]
    [<InlineData( 0UL, 100UL, 10UL, 10UL, true )>]
    [<InlineData( 0UL, 101UL, 10UL, 10UL, false )>]
    [<InlineData( 9UL, 10UL, 10UL, 10UL, true )>]
    [<InlineData( 9UL, 11UL, 10UL, 10UL, false )>]
    [<InlineData( 10UL, 0UL, 10UL, 10UL, true )>]
    [<InlineData( 10UL, 1UL, 10UL, 10UL, false )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFEUL, 10UL, 0xFFFFFFFFFFFFFFFFUL, 10UL, true )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFEUL, 11UL, 0xFFFFFFFFFFFFFFFFUL, 10UL, false )>]
    member _.CheckAccessRange_001 ( sBlkPos : uint64 ) ( trBytes : uint64 ) ( mediaBlks : uint64 ) ( blkSize : uint64 ) ( expr : bool ) =
        let r = Functions.CheckAccessRange ( blkcnt_me.ofUInt64 sBlkPos ) trBytes mediaBlks blkSize
        Assert.StrictEqual( expr, r )

    [<Theory>]
    [<InlineData( 0UL, 0UL, 0UL, true )>]
    [<InlineData( 0UL, 0UL, 10UL, true )>]
    [<InlineData( 0UL, 10UL, 10UL, true )>]
    [<InlineData( 0UL, 11UL, 10UL, false )>]
    [<InlineData( 9UL, 1UL, 10UL, true )>]
    [<InlineData( 9UL, 2UL, 10UL, false )>]
    [<InlineData( 10UL, 0UL, 10UL, true )>]
    [<InlineData( 10UL, 1UL, 10UL, false )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFEUL, 1UL, 0xFFFFFFFFFFFFFFFFUL, true )>]
    [<InlineData( 0xFFFFFFFFFFFFFFFEUL, 2UL, 0xFFFFFFFFFFFFFFFFUL, false )>]
    [<InlineData( 0x8000000000000000UL, 0x8000000000000000UL, 0xFFFFFFFFFFFFFFFFUL, false )>]
    member _.CheckAccessRangeBlock_001 ( sBlkPos : uint64 ) ( trBlks : uint64 ) ( mediaBlks : uint64 ) ( expr : bool ) =
        let r = Functions.CheckAccessRangeBlock ( blkcnt_me.ofUInt64 sBlkPos ) ( blkcnt_me.ofUInt64 trBlks ) ( blkcnt_me.ofUInt64 mediaBlks )
        Assert.StrictEqual( expr, r )

    [<Theory>]
    [<InlineData( 0UL,  10UL, 20UL, 10UL, false )>]
    [<InlineData( 0UL,  10UL, 20UL, 0UL,  false )>]
    [<InlineData( 0UL,  10UL, 10UL, 10UL, false )>]
    [<InlineData( 0UL,  10UL, 10UL, 0UL,  false )>]
    [<InlineData( 0UL,  20UL, 10UL, 20UL, true  )>]
    [<InlineData( 0UL,  20UL, 10UL, 10UL, true  )>]
    [<InlineData( 0UL,  20UL, 10UL, 0UL,  true  )>]
    [<InlineData( 10UL, 20UL, 10UL, 30UL, true  )>]
    [<InlineData( 10UL, 20UL, 10UL, 20UL, true  )>]
    [<InlineData( 10UL, 20UL, 10UL, 10UL, true  )>]
    [<InlineData( 10UL, 20UL, 10UL, 0UL,  true  )>]
    [<InlineData( 20UL, 20UL, 0UL,  50UL, true  )>]
    [<InlineData( 20UL, 20UL, 0UL,  40UL, true  )>]
    [<InlineData( 20UL, 20UL, 0UL,  30UL, true  )>]
    [<InlineData( 20UL, 20UL, 0UL,  20UL, false )>]
    [<InlineData( 20UL, 20UL, 0UL,  10UL, false )>]
    [<InlineData( 20UL, 20UL, 0UL,  0UL,  false )>]
    [<InlineData( 10UL, 0UL,  20UL, 10UL, false )>]
    [<InlineData( 10UL, 0UL,  20UL, 0UL,  false )>]
    [<InlineData( 10UL, 0UL,  10UL, 10UL, true  )>]
    [<InlineData( 10UL, 0UL,  10UL, 0UL,  true  )>]
    [<InlineData( 10UL, 0UL,  0UL,  20UL, true  )>]
    [<InlineData( 10UL, 0UL,  0UL,  10UL, false )>]
    [<InlineData( 10UL, 0UL,  0UL,  0UL,  false )>]
    [<InlineData( 0xFFFFFFFFFFFFFFF0UL, 255UL, 0xFFFFFFFFFFFFFFF5UL, 10UL, true )>]
    [<InlineData( 0xFFFFFFFFFFFFFFF5UL, 10UL, 0xFFFFFFFFFFFFFFF0UL, 255UL, true )>]
    member _.CheckOverlap_uint64_001 ( a : uint64 ) ( b : uint64 ) ( c : uint64 ) ( d: uint64 ) ( expr : bool ) =
        let r = Functions.CheckOverlap_uint64 a b c d
        Assert.StrictEqual( expr, r )

    [<Theory>]
    [<InlineData( 0u,  10u, 20u, 10u, false )>]
    [<InlineData( 0u,  10u, 20u, 0u,  false )>]
    [<InlineData( 0u,  10u, 10u, 10u, false )>]
    [<InlineData( 0u,  10u, 10u, 0u,  false )>]
    [<InlineData( 0u,  20u, 10u, 20u, true  )>]
    [<InlineData( 0u,  20u, 10u, 10u, true  )>]
    [<InlineData( 0u,  20u, 10u, 0u,  true  )>]
    [<InlineData( 10u, 20u, 10u, 30u, true  )>]
    [<InlineData( 10u, 20u, 10u, 20u, true  )>]
    [<InlineData( 10u, 20u, 10u, 10u, true  )>]
    [<InlineData( 10u, 20u, 10u, 0u,  true  )>]
    [<InlineData( 20u, 20u, 0u,  50u, true  )>]
    [<InlineData( 20u, 20u, 0u,  40u, true  )>]
    [<InlineData( 20u, 20u, 0u,  30u, true  )>]
    [<InlineData( 20u, 20u, 0u,  20u, false )>]
    [<InlineData( 20u, 20u, 0u,  10u, false )>]
    [<InlineData( 20u, 20u, 0u,  0u,  false )>]
    [<InlineData( 10u, 0u,  20u, 10u, false )>]
    [<InlineData( 10u, 0u,  20u, 0u,  false )>]
    [<InlineData( 10u, 0u,  10u, 10u, true  )>]
    [<InlineData( 10u, 0u,  10u, 0u,  true  )>]
    [<InlineData( 10u, 0u,  0u,  20u, true  )>]
    [<InlineData( 10u, 0u,  0u,  10u, false )>]
    [<InlineData( 10u, 0u,  0u,  0u,  false )>]
    [<InlineData( 0xFFFFFFF0u, 255u, 0xFFFFFFF5u, 10u, true )>]
    [<InlineData( 0xFFFFFFF5u, 10u, 0xFFFFFFF0u, 255u, true )>]
    member _.CheckOverlap_uint32_001 ( a : uint32 ) ( b : uint32 ) ( c : uint32 ) ( d: uint32 ) ( expr : bool ) =
        let r = Functions.CheckOverlap_uint32 a b c d
        Assert.StrictEqual( expr, r )

    [<Fact>]
    member _.CompareMultiLevelKey_001() =
        let r = Functions.CompareMultiLevelKey Array.empty Array.empty
        Assert.True(( r = 0 ))

    [<Fact>]
    member _.CompareMultiLevelKey_002() =
        let r = Functions.CompareMultiLevelKey [| "a" |] Array.empty
        Assert.True(( r = 1 ))

    [<Fact>]
    member _.CompareMultiLevelKey_003() =
        let r = Functions.CompareMultiLevelKey Array.empty [| "a" |]
        Assert.True(( r = -1 ))

    [<Fact>]
    member _.CompareMultiLevelKey_004() =
        let r = Functions.CompareMultiLevelKey [| "b" |] [| "a" |]
        Assert.True(( r = 1 ))

    [<Fact>]
    member _.CompareMultiLevelKey_005() =
        let r = Functions.CompareMultiLevelKey [| "a" |] [| "b" |]
        Assert.True(( r = -1 ))

    [<Fact>]
    member _.CompareMultiLevelKey_006() =
        let r = Functions.CompareMultiLevelKey [| "a" |] [| "a" |]
        Assert.True(( r = 0 ))

    [<Fact>]
    member _.CompareMultiLevelKey_007() =
        let r = Functions.CompareMultiLevelKey [| "x"; "y"; "z"; "a"; "b" |] [| "x"; "y"; "z"; ""; "b" |]
        Assert.True(( r = 1 ))

    [<Fact>]
    member _.SearchAndConvert_001() =
        let d = new Dictionary< int32, int32 >()
        let r = Functions.SearchAndConvert d 0 id -1
        Assert.True(( r = -1 ))

    [<Fact>]
    member _.SearchAndConvert_002() =
        let d = new Dictionary< int32, int32 >()
        d.Add( 1, 1 )
        let r = Functions.SearchAndConvert d 0 id -1
        Assert.True(( r = -1 ))

    [<Fact>]
    member _.SearchAndConvert_003() =
        let d = new Dictionary< int32, int32 >()
        d.Add( 1, 1 )
        let r = Functions.SearchAndConvert d 1 ( fun i -> i / 0 ) -1
        Assert.True(( r = -1 ))

    [<Fact>]
    member _.SearchAndConvert_004() =
        let d = new Dictionary< int32, int32 >()
        d.Add( 1, 1 )
        let r = Functions.SearchAndConvert d 1 ( fun i -> i + 1 ) 2
        Assert.True(( r = 2 ))

    [<Fact>]
    member _.DivideRespDataSegment_001() =
        let r = Functions.DivideRespDataSegment 0u 0u 0u 0u
        Assert.True(( r.Length = 0 ))

    [<Fact>]
    member _.DivideRespDataSegment_002() =
        let r = Functions.DivideRespDataSegment 0u 50u 100u 100u
        Assert.True(( r.Length = 1 ))
        Assert.True(( r.[0] = struct( 0u, 50u, true ) ))

    [<Fact>]
    member _.DivideRespDataSegment_003() =
        let r = Functions.DivideRespDataSegment 0u 100u 100u 100u
        Assert.True(( r.Length = 1 ))
        Assert.True(( r.[0] = struct( 0u, 100u, true ) ))

    [<Fact>]
    member _.DivideRespDataSegment_004() =
        let r = Functions.DivideRespDataSegment 0u 200u 100u 100u
        Assert.True(( r.Length = 2 ))
        Assert.True(( r.[0] = struct( 0u, 100u, true ) ))
        Assert.True(( r.[1] = struct( 100u, 100u, true ) ))

    [<Fact>]
    member _.DivideRespDataSegment_005() =
        let r = Functions.DivideRespDataSegment 0u 300u 200u 100u
        Assert.True(( r.Length = 3 ))
        Assert.True(( r.[0] = struct( 0u, 100u, false ) ))
        Assert.True(( r.[1] = struct( 100u, 100u, true ) ))
        Assert.True(( r.[2] = struct( 200u, 100u, true ) ))

    [<Fact>]
    member _.DivideRespDataSegment_006() =
        let r = Functions.DivideRespDataSegment 0u 300u 100u 200u
        Assert.True(( r.Length = 3 ))
        Assert.True(( r.[0] = struct( 0u, 100u, true ) ))
        Assert.True(( r.[1] = struct( 100u, 100u, true ) ))
        Assert.True(( r.[2] = struct( 200u, 100u, true ) ))

    [<Fact>]
    member _.DivideRespDataSegment_007() =
        let r = Functions.DivideRespDataSegment 0u 300u 120u 80u
        Assert.True(( r.Length = 5 ))
        Assert.True(( r.[0] = struct( 0u, 80u, false ) ))
        Assert.True(( r.[1] = struct( 80u, 40u, true ) ))
        Assert.True(( r.[2] = struct( 120u, 80u, false ) ))
        Assert.True(( r.[3] = struct( 200u, 40u, true ) ))
        Assert.True(( r.[4] = struct( 240u, 60u, true ) ))

    [<Fact>]
    member _.DivideRespDataSegment_008() =
        let r = Functions.DivideRespDataSegment 1000u 300u 120u 80u
        Assert.True(( r.Length = 5 ))
        Assert.True(( r.[0] = struct( 1000u, 80u, false ) ))
        Assert.True(( r.[1] = struct( 1080u, 40u, true ) ))
        Assert.True(( r.[2] = struct( 1120u, 80u, false ) ))
        Assert.True(( r.[3] = struct( 1200u, 40u, true ) ))
        Assert.True(( r.[4] = struct( 1240u, 60u, true ) ))

    [<Fact>]
    member _.IPAddressToString_001() =
        let ip = IPAddress.Parse "192.168.1.1"
        let r = Functions.IPAddressToString ip "abc"
        Assert.True(( r = "192.168.1.1" ))

    [<Fact>]
    member _.IPAddressToString_002() =
        let ip = IPAddress.Parse "::FFFF:192.168.111.222"
        let r = Functions.IPAddressToString ip "abc"
        Assert.True(( r = "192.168.111.222" ))

    [<Fact>]
    member _.IPAddressToString_003() =
        let ip = IPAddress.Parse "1111:2222:3333:4444:5555:6666:7777:8888"
        let r = Functions.IPAddressToString ip "abc"
        Assert.True(( r = "[1111:2222:3333:4444:5555:6666:7777:8888]" ))

    [<Fact>]
    member _.IPAddressToString_004() =
        let ip = IPAddress.Parse "::1"
        let r = Functions.IPAddressToString ip "abc"
        Assert.True(( r = "[::1]" ))

    [<Fact>]
    member _.ConfiguredNetPortAddressToTargetAddressStr_001() =
        let r = Functions.ConfiguredNetPortAddressToTargetAddressStr "abc" ValueNone
        Assert.True(( r = "abc" ))

    [<Fact>]
    member _.ConfiguredNetPortAddressToTargetAddressStr_002() =
        let r = Functions.ConfiguredNetPortAddressToTargetAddressStr "192.168.1.1" ValueNone
        Assert.True(( r = "192.168.1.1" ))

    [<Fact>]
    member _.ConfiguredNetPortAddressToTargetAddressStr_003() =
        let ip = IPAddress.Parse "192.168.1.1"
        let r = Functions.ConfiguredNetPortAddressToTargetAddressStr "" ( ValueSome ip )
        Assert.True(( r = "192.168.1.1" ))

    [<Fact>]
    member _.ConfiguredNetPortAddressToTargetAddressStr_004() =
        let r = Functions.ConfiguredNetPortAddressToTargetAddressStr "" ValueNone
        Assert.True(( r = "" ))

    [<Fact>]
    member _.ConnectToServer_001() =
        let portNo = GlbFunc.nextTcpPortNo()
        [|
            fun () -> task {
                do! Task.Yield()
                use listener = new TcpListener( IPAddress.IPv6Loopback, portNo )
                listener.Start ()
                use r = new NetworkStream( listener.AcceptSocket () )
                listener.Stop()
                r.Close()
            };
            fun () -> task {
                do! Task.Delay 50
                use! p = Functions.ConnectToServer "::1" portNo 1000 1 1
                p.Close()
            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore

    [<Fact>]
    member _.ConnectToServer_002() =
        task {
            let portNo = GlbFunc.nextTcpPortNo()
            try
                let! r = Functions.ConnectToServer "::1" portNo 200 1 1
                Assert.Fail __LINE__
            with
            | :? IOException as x ->
                Assert.StartsWith( "Failed to connect", x.Message )
        }

    [<Fact>]
    member _.ConnectToServer_003() =
        let portNo = GlbFunc.nextTcpPortNo()
        [|
            fun () -> task {
                do! Task.Delay 500
                use listener = new TcpListener( IPAddress.IPv6Loopback, portNo )
                listener.Start ()
                use r = new NetworkStream( listener.AcceptSocket () )
                listener.Stop()
                r.Close()
            };
            fun () -> task {
                do! Task.Yield()
                use! p = Functions.ConnectToServer "::1" portNo 200 100 10
                p.Close()
            };
        |]
        |> Functions.RunTaskInPallalel
        |> Functions.RunTaskSynchronously
        |> ignore

