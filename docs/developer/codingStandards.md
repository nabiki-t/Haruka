# Haruka Coding Conventions

## Table of Contents

1. [Formatting](#1-formatting)
2. [Data Types and Type Annotations](#2-data-types-and-type-annotations)
3. [Comments and Documentation](#3-comments-and-documentation)
4. [Class Design](#4-class-design)
5. [Naming Rules](#5-naming-rules)
6. [Constants](#6-constants)
7. [Namespaces and Modules](#7-namespaces-and-modules)
8. [Mutability and Loops](#8-mutability-and-loops)
9. [Function Composition](#9-function-composition)
10. [Output Parameters](#10-output-parameters)
11. [Parallel Processing](#11-parallel-processing)
12. [API Calls](#12-api-calls)
13. [Collections](#13-collections)
14. [Reflection and Code Quotations](#14-reflection-and-code-quotations)
15. [Attributes](#15-attributes)
16. [Exceptions](#16-exceptions)
17. [Memory Management](#17-memory-management)
18. [Exceptions for Test Cases](#18-exceptions-for-test-cases)

## 1. Formatting

### 1.1 Spacing

#### Parentheses

Put spaces just inside parentheses.

```fsharp
let a = ( 1 + 2 )
let func1 ( a1 : int32 ) ( a2 : string ) : unit =
    printfn "%d : %s" a1 a2
```

Do not write code in the following form:

```fsharp
let a = (1 + 2)
let func1 (a1 : int32)(a2 : string) : unit =
    printfn "%d : %s" a1 a2
```

- The space between a function name and its first argument in a function definition is optional.
- When a function takes two or more arguments, put a space between arguments.
- If the contents of parentheses are empty, write them without spaces.

```fsharp
// OK
let foo () = bar()
// NG
let goo ( ) = bar( )
```

For a function call, the space between the function name and its arguments may be chosen according to readability. All of the following are acceptable:

```fsharp
let foo() : unit =
    // All of these calls to exit are acceptable.
    exit( 0 )
    exit ( 0 )
    exit 0
```

When a function call has multiple arguments, put a space between the arguments.

```fsharp
let foo() : unit =
    printfn "%d-%d" ( 0 ) ( 1 )     // OK
    printfn "%d-%d"( 0 )( 1 )       // NG
```

#### Assignment and Operators

Put spaces before and after `=` and other operators.

```fsharp
let foo() : unit =
    if 0 = 0 then
        printfn "%d" ( 0 + 1 * 5 )
```

Do not write code in the following form:

```fsharp
let foo() : unit=
    if 0=0 then
        printfn "%d" ( 0+1*5 )
```

#### Name and Type Separator

Put spaces before and after the `:` used to separate a name from its type.

#### Inside `[` and `]`

When `[` and `]` are used as array accessors, write a single-digit value or number without spaces. Otherwise, put spaces inside the brackets.

```fsharp
let foo( a : int ) ( bbb : int ) : unit =
    let v = Array.zeroCreate<byte> 10
    printfn "%d" ( v.[0] )        // No spaces
    printfn "%d" ( v.[a] )        // No spaces
    printfn "%d" ( v.[ 1 + 2 ] )  // Spaces required
    printfn "%d" ( v.[ a + 1 ] )  // Spaces required
    printfn "%d" ( v.[ bbb ] )    // Spaces required
```

Do not write code in the following form:

```fsharp
let foo( a : int ) ( bbb : int ) : unit =
    let v = Array.zeroCreate<byte> 10
    printfn "%d" ( v.[ 0 ] )      // Unnecessary spaces
    printfn "%d" ( v.[ a ] )      // Unnecessary spaces
    printfn "%d" ( v.[1 + 2] )    // Spaces required inside brackets
    printfn "%d" ( v.[a + 1] )    // Spaces required inside brackets
    printfn "%d" ( v.[bbb] )      // Spaces required inside brackets
```

When `[` and `]` are used for list expressions, always put spaces inside them. This rule does not apply when the expression is split across lines.

```fsharp
// OK
let v1 = [ 0 ]

// NG
let v2 = [1; 2; 3]

// OK: no unnecessary spaces are required at the beginning or end of a line.
let v3 = [
    'a';
    'b';
]

// OK: no unnecessary spaces are required at the end of a line.
let v4 =
    [
        'a';
        'b';
    ]
```

The same rules apply to arrays (`[||]`) and sequence expressions (`seq {}`).

#### Periods

Do not put spaces around the period used for member access.

```fsharp
// OK
let v1 = Array.zeroCreate<byte>( 10 )

// NG
let v2 = Array . zeroCreate<byte>( 10 )
```

The same rule applies to array indexing. Although recent F# syntax allows the period to be omitted for array indexing, continue to use the older form for the time being.

#### Type Arguments

If there is one type argument inside `<` and `>`, write it without spaces. If there are multiple type arguments, put spaces inside the angle brackets.

```fsharp
// One type argument: no spaces.
let v = Array.zeroCreate<byte> 10

// Multiple type arguments: spaces required.
let d = Dictionary< int, int >()
```

#### Commas and Semicolons

When values are listed with commas or semicolons, do not put a space before the comma or semicolon, but put a space after it. If the comma or semicolon is at the end of a line, no space is required after it.

```fsharp
let ( a, b, c ) = ( 1, 2, 3 )
let v = [| 0; 1; 2 |]
type Taa = {
  // No space is required after a semicolon at the end of a line.
  Aaa : int;
  Bbb : int;
}
```

#### Indentation

Unless otherwise noted, use four spaces for indentation. Do not use tab characters. Follow the indentation required by F# syntax.

### 1.2 Line Breaks

#### Values and Ordinary Statements

In principle, write each value assignment or ordinary statement on one line. Consider a line break when the line becomes long, approximately 120 characters or more including indentation.

```fsharp
// This can be written on one line.
let a = ( 0 + 1 + 2 + 3 )

// Consider line breaks when the statement becomes long.
let foo() : unit =
    let long_long_long_long_name =
        printfn
            "aaaaaaaaaaa-%d-bbbbbbbbbbbbbbbbb"
            ( 0 + 1 + 2 + 3 )
    ()
```

#### `if` Statements

In principle, put a line break immediately after `then` and `else`. A very short `if` expression may be written on one line.

```fsharp
let foo ( a : int ) : unit =
    if a = 0 then
        printfn "a is zero."
        5
    elif a = 1 then
        printfn "a is one."
        5
    else
        printfn "unknown"
        0

let goo ( g : int ) : int =
    // A very short expression may be written on one line.
    if g = 0 then 1 else 0
```

If a condition becomes long, approximately exceeding 120 characters on one line including indentation, insert line breaks as appropriate.

```fsharp
let foo ( a : int ) : unit =
    if ( a = 0 ) || ( a = 1 ) || ( a = 2 ) ||
        ( a = 3 ) || ( a = 4 ) || ( a = 5 ) then
        printfn "aaa"
```

#### Functions and Methods

In principle, write a function definition (the function name and arguments) on one line. Consider line breaks when it exceeds approximately 120 characters including indentation.

```fsharp
type ClassFoo() =
    // If short, write the function or method name and arguments on one line.
    member _.foo () : unit =
        printfn "abc"

    // If long, use line breaks.
    member _.LongLongLongLongName
        ( longlonglonglong_a : int )
        ( longlonglonglong_b : int )
        ( longlonglonglong_c : int )
        ( longlonglonglong_d : int ) : unit =
        printfn "abc"
```

Put a line break after the `=` that follows a function name, method name, or arguments. The only exception is a very simple property definition, which may be written on one line.

```fsharp
type ClassFoo ( v : int ) =
    let m_A = v

    // A simple property definition may be written on one line.
    member _.A = m_A

    // Except for properties, always put the method body on another line,
    // even when the method is simple.
    member _.foo() : int =
        m_A
```

#### Discriminated Unions

Do not write a discriminated union on one line. Write `type` through `=` on one line and put each case identifier on its own line.

```fsharp
// This form is not allowed.
type Aaa = Aaa1 | Bbb2 | Ccc3

// Split the cases into separate lines.
type Aaa =
    // Explain what Aaa1 means and how it is used.
    | Aaa1
    // Explain what Bbb2 means and how it is used.
    | Bbb2
    // Explain what Ccc3 means and how it is used.
    | Ccc3
```

#### Record Types

Use one of the following forms for record type definitions:

```fsharp
// For a relatively small record.
type Record001 = {
    field101 : int;
    field102 : int;
}

// For a relatively large record.
type Record002 =
    {
        field201 : int;
        field202 : int;
    }
```

Either form is acceptable, but use a consistent form within a single source file. Do not write a record definition on one line, even if it has only a few fields.

#### List and Sequence Expressions

Use one of the following forms for list and sequence expressions:

```fsharp
// For a very small expression.
let v1 = [ 0; 1; 2; ]

// For a relatively small expression.
let v2 = [
    0;
    1;
    2;
]

// For a large expression.
let v3 =
    [
        0;
        1;
        2;
    ]
```

### 1.3 Blank Lines

#### Statements Within a Function

Do not insert blank lines within a meaningful block, a series of related operations, a group that is easier to understand as a whole, or operations with a close relationship. Conversely, insert blank lines as appropriate between distinguishable processing blocks, between blocks that are easier to consider separately, and at block boundaries.

While observing these rules, avoid blocks without blank lines becoming too long. A block of approximately 20 lines or more without a blank line suggests that some processing may need to be reviewed. However, do not mechanically insert a blank line every 20 lines. Repeated lines of the same form may continue for many lines without causing a problem.

```fsharp
let msg001 = "message1" + val.[0]
let msg002 = "message2" + val.[1]
let msg003 = "message3" + val.[0]
let msg004 = "message4" + val.[2]
let msg005 = "message5" + val.[4]
let msg006 = "message6" + val.[3]
let msg007 = "message7" + val.[2]
```

In such cases, decide whether blank lines or comments are needed based on semantic boundaries rather than line count.

Do not insert excessive blank lines. Do not leave two or more consecutive blank lines.

When inserting a single-line comment, put one blank line before the comment. However, if the comment appears before the indentation increases, no preceding blank line is required.

```fsharp
let fun1() : unit =
    let a1 = 0

    // This comment is preceded by a blank line.
    printfn "%d" a1
    printfn "%d" ( a1 + 1 )
    printfn "%d" ( a1 + 2 )

    // This comment is also preceded by a blank line.
    if a1 = 0 then
        // No blank line is needed here because the indentation increases.
        printfn "true1"
        printfn "true2"
    else
        // No blank line is needed here because the indentation increases.
        printfn "false1"
        printfn "false2"
```

#### Before Functions

Put an XML comment immediately before a function or method, and put exactly one blank line before that XML comment.

```fsharp
/// <summary>
///  Description of the function.
/// </summary>
let fun1() : unit =
    printfn "dummy"

/// <summary>
///  Description of the function.
/// </summary>
let fun2() : unit =
    printfn "dummy"
```

#### Record, Discriminated Union, and Enumeration Definitions

Do not insert a blank line before a single-line comment for members of a record type, discriminated union, or enumeration type.

```fsharp
/// This comment is required (preferably an XML comment).
/// A blank line is required before this comment.
type rec001 = {
    // Description; no blank line is required before this comment.
    a001 : int32;
    // Description; no blank line is required before this comment.
    a002 : int32;
    // Description; no blank line is required before this comment.
    a003 : int32;
}

/// This comment is required (preferably an XML comment).
/// A blank line is required before this comment.
type rec002 = {
    // Description; no blank line is required before this comment.
    b001 : string;
}
```

The same comment rules apply to discriminated unions and enumeration types. A comment for the type itself is required, preferably as an XML comment, and a blank line is required before it.

Record types and discriminated unions can contain member functions. In that case, follow the same rules as for class methods.

## 2. Data Types and Type Annotations

### 2.1 Built-in Data Types

Use the following built-in types for basic data:

- `byte`
- `sbyte`
- `int16`
- `uint16`
- `int32`
- `uint32`
- `int64`
- `uint64`
- `float32`
- `float`
- `decimal`
- `char`
- `unit`
- `string`
- `BigInt`
- `bool`

Other types may be used when necessary, but do not use `int` or `uint`. In particular, never use `uint`, because its appearance is easily confused with `unit`.

Use unsigned data types whenever possible for values that cannot be negative. If an API specification or language syntax requires an `int` type, as with arrays or file I/O, cast to `int` immediately before making the call.

When performing calculations, take care not to lose information. For example, do not casually cast a `uint64` value to `int` for calculation. Always pay close attention to the minimum and maximum values being handled and prevent digit overflow and loss of precision.

When making a conditional decision after arithmetic, such as determining whether `a + b` is less than `c`, always consider the possibility that `a + b` will overflow.

For example, if `a` is `0xFFFFFFFFFFFFFFFFUL`, `b` is `1UL`, and `c` is `2UL`, the following code returns `"true"` because of overflow:

```fsharp
let foo ( a : uint64 ) ( b : uint64 ) ( c : uint64 ) : string =
    if a + b < c then
        "true"
    else
        "false"
```

To account for overflow, write the condition as follows:

```fsharp
let foo ( a : uint64 ) ( b : uint64 ) ( c : uint64 ) : string =
    if a + b < c && a <= a + b then
        "true"
    else
        "false"
```

### 2.2 Type Annotations

#### Functions and Methods

Explicitly specify the data types of arguments and return values in function and method definitions.

```fsharp
type ClassFoo() =
    // Explicitly specify the type names.
    member _.foo ( a : int ) ( b : string ) : unit =
        printfn "%d : %s" a b
```

#### Value Bindings

When binding a value other than a function with `let` inside a function, do not specify its type.

```fsharp
let foo ( a : int ) : unit =
    // No type annotation is needed.
    let b = a + 1
    printfn "%d" b

    // This annotation is excessive; avoid it.
    let c : int = b + 1
    printfn "%d" c
```

Do not explicitly specify lambda parameter types unless the syntax requires them.

```fsharp
let foo() : unit =
    // The type of itr does not need to be specified.
    [ 0 .. 10 ]
    |> List.iter ( fun itr -> printfn "%d" itr )

    // This is excessive; avoid it.
    [ 0 .. 10 ]
    |> List.iter ( fun ( itr : int ) -> printfn "%d" itr )
```

#### Anonymous Record Types

Do not use anonymous record types.

## 3. Comments and Documentation

### 3.1 Overall File Structure

Write comments for the entire file using the following structure:

```text
//=============================================================================
// Project name
// File name : Description of the entire file, part 1
// Description of the entire file, part 2
//

//=============================================================================
// Namespace declaration

namespace NamespaceName

//=============================================================================
// Import declaration

open System
open Name1
open Name2

//=============================================================================
// Type definition

// Definitions of relatively small types used by the main class in this file.
// If the definitions become large, consider placing them in separate source files.
type TypeName = ...

//=============================================================================
// Class implementation

// Definition of the main class defined in this file.
type ClassName() =
    ...
```

### 3.2 XML Comments for Functions and Methods

Write .NET XML comments for functions and methods. At minimum, use the following tags:

- `summary`
- `param`
- `returns`

Document `param` for every argument. It may be omitted when there are no arguments (only a `unit` value).

The `returns` tag may be omitted when the return value is `unit`, `Task`, or `Task<unit>`. When the return value is a task with a result, such as `Task<int>`, it is not necessary to mention that a `Task` is returned; describe the result instead.

For example:

```fsharp
/// <summary>
///  Waits for 10 ms.
/// </summary>
/// <returns>
///  Returns true if the operation succeeds; otherwise, returns false.
/// </returns>
let foo() : Task<bool> =
    task {
        do! Task.Delay 10
        return true
    }
```

Although the return type is `Task<bool>`, the comment only needs to describe the Boolean result. There is no need to discuss the `Task` type in detail.

Use the `remarks` tag for precautions, prerequisites, and other notes about a function or method.

XML comments are not required for functions defined inside another function.

```fsharp
/// <summary>
///  Example of a function defined inside another function.
/// </summary>
let foo() : unit =
    printfn "a"

    // Summarize the processing of goo. An XML comment is not required.
    let goo ( a : int ) : int =
        a + 1

    printfn "b : %d" ( goo 0 )
```

### 3.3 Comments for Class Definitions

Put .NET XML comments before class definitions, following the same rules as for functions.

### 3.4 Comments for Class Member Values

For simple class member values that are not methods, add a concise description of their purpose or use. If the description is short, use a `///` comment. If it is long, use a `summary` tag.

```fsharp
// The class comment is omitted here.
type ClassFoo() =
    /// Short comment.
    let m_Value1 = 0

    /// <summary>
    ///  Long comment 1.
    ///  Long comment 2.
    ///  Long comment 3.
    /// </summary>
    let m_Value2 = 1
```

### 3.5 Single-Line Comments Inside Functions

For each meaningful block of processing inside a function or method, add a concise comment describing the processing, its overview, or precautions that are not apparent from the code. Also document intent, design decisions, prerequisites that must hold during execution, and anything that affects subsequent processing when these are not clear from the code alone.

### 3.6 General Comment Rules

- Write comments in English.
- Do not use emoji or kaomoji. Use ASCII characters only.
- Use program concepts such as class names, function names, and processes as subjects. Do not introduce people with subjects such as "I" or "you".
- Do not use abstract or subjective words and expressions. Discuss concrete processing.
- Do not repeatedly state rules or requirements already covered by this coding convention or the requirements. These are implicit project-wide expectations, not matters to advertise in comments.
- Do not translate the program's processing line by line into natural language. Comment on the overview of a meaningful block of code instead.
- In XML comments, do not use `<` or `>` because they can be confused with XML tag delimiters. If they are unavoidable, such as when writing program code, use an XML CDATA section.
- When describing a file, value, or other target, a noun-only description is possible, but a descriptive sentence is preferable.
- Do not use parentheses, hyphens, colons, or semicolons to supplement a sentence. These often indicate that the explanation has been abbreviated carelessly. Explain correctly using grammar without those punctuation marks.
- Indent comments to the same level as the code they describe.
- In principle, put comments immediately before the code they describe. Do not normally use end-of-line comments. They may be used when similar processing appears on multiple lines and a concise explanation of the point is useful, provided the line does not become excessively long.
- Do not use multiline comments (`(* ... *)`). This form can also insert comments into part of a line of code, which is not allowed. Use a whole line for a comment or put a comment at the end of a line.

Consider the following file-I/O example. The processing is only an example and has no particular importance.

```fsharp
async {
    // Allocate the return buffer only once to minimize memory allocation.
    let buffer = Array.zeroCreate<byte> count

    let rec loop retryCount =
        async {
            try
                use stream = FileStream( "a.txt", FileMode.Open )
                let _ = stream.Seek( offset, SeekOrigin.Begin )

                // Use .NET Memory<T> for asynchronous reading without extra allocations.
                let memory = Memory<byte>( buffer )
                let! bytesRead = stream.ReadAsync( memory ).AsTask() |> Async.AwaitTask

                if bytesRead = count then
                    return Some buffer
                else
                    return None
            with
                | :? IOException as ex when retryCount < maxRetries ->
                    printfn "Read failed. Retrying in %d ms... (Reason: %s)" delayMs ex.Message
                    // Wait asynchronously without blocking the thread.
                    do! Async.Sleep delayMs
                    return! loop ( retryCount + 1 )
                | ex ->
                    printfn "An error occurred or the retry limit was reached: %s" ex.Message
                    return None
        }

    let! result = loop 0
    return result
}
```

There are three comments in this example, and all are inappropriate:

- "Allocate the return buffer only once to minimize memory allocation": minimizing memory allocation is a general requirement, not something to advertise in a comment. If tricky code is written to reduce allocation, state the design intent. Do not comment on matters that are obvious from the code.
- "Use .NET Memory<T> for asynchronous reading without extra allocations": using a particular API is apparent from the code. If an unusual or counterintuitive use requires explanation as design intent, document that intent; do not comment on what is visible.
- "Wait asynchronously without blocking the thread": using asynchronous processing and avoiding thread blocking are requirements and project-wide considerations, not matters to state in a comment.

## 4. Class Design

### 4.1 Method Order

In principle, arrange class methods in approximately the following order:

1. Primary constructor
2. Values used within the class (`let`)
3. Processing in the constructor (`do`)
4. Additional constructors
5. Properties
6. Interface methods
7. Event handlers (GUI only)
8. Public instance methods
9. Private instance methods
10. Public static methods
11. Private static methods

Depending on the characteristics of the class, a better definition order may be used instead.

### 4.2 Self-Identifiers

Use `this` as the self-identifier of a class method when it is needed. Use `_` when the method does not use a self-identifier.

```fsharp
// Use this when a self-identifier is needed at class level.
type ClassFoo() =
    // Use _ for methods that do not need a self-identifier.
    member _.foo1() : unit =
        printfn "ClassFoo::foo1"

    // Use this for methods that need a self-identifier.
    member this.foo2() : unit =
        this.foo1()

// Use this when a self-identifier is needed at class level.
type ClassGoo() as this =
    let a = 0
    let b : unit -> unit = this.goo1
    member _.goo1() : unit =
        printfn "ClassFoo::foo1"
```

### 4.3 Internal State

For F#, the ideal is for a class not to have mutable internal state. In practice, it is impossible to eliminate state entirely, so a class with state may be unavoidable for functional or performance reasons.

The preferred order is:

1. A class with no internal data, consisting only of static methods.
2. A class with internal data whose values are not updated. To change a value, create a different instance.
3. A class with internal data whose values are updated.

```fsharp
// No internal data; static methods only.
type DataRec = {
    Aaa : int;
}

type AHandler() =
    static member Print ( r : DataRec ) : unit =
        printfn "%d" r.Aaa
    static member Add ( r : DataRec ) : DataRec =
        { Aaa = r.Aaa + 1 }
```

```fsharp
// Internal data, but values are not updated.
type TData( v : int ) =
    let m_Aaa = v
    member _.Aaa = m_Aaa
    member _.Print() : unit =
        printfn "%d" r.Aaa
    member _.Add() : TData =
        TData( m_Aaa + 1 )
    // For this class, it is desirable to also define static methods
    // corresponding to Print and Add.
```

For an immutable class with internal data, consider using a value type if the data is small.

```fsharp
// Internal data whose values are updated.
type TData( v : int ) =
    let mutable m_Aaa = v
    member _.Aaa = m_Aaa
    member _.Print() : unit =
        printfn "%d" r.Aaa
    member _.Add() : unit =
        m_Aaa <- m_Aaa + 1
```

The same applies not only when a class directly has a `mutable` member, but also when it retains values through a `Dictionary` or similar collection.

## 5. Naming Rules

### 5.1 General Rules

Use concise English words or a few English words that express the essence of the thing being named. Use a noun or noun-like name for anything other than a method. Use a verb-plus-noun combination for a method name.

In principle, do not abbreviate words. If a name becomes very long (approximately 32 characters or more), truncate it using a clear, commonly understood abbreviation. Do not truncate it merely to make it exactly 32 characters. Clarity and readability are the important goals.

F# allows any string containing spaces to be used as a name by enclosing it in double backticks, but such names must not be used.

Except for the exceptions below, do not use acronyms that indicate a type or kind (for example, Hungarian notation). The exceptions are:

- Interface names start with an uppercase `I`.
- Class member values start with `m_`.

### 5.2 Class and Method Names

Use PascalCase (uppercase initial camel case). If there is a reason to separate parts of a name, a name using `_` is also acceptable.

### 5.3 Values Used Within a Class

Values used within a class (those defined with `let`) start with `m_`, followed by camel case from the third character onward.

```fsharp
// Primary constructor arguments can be used throughout the class, so
// arguments considered class-wide values have the m_ prefix.
// Values used only in the constructor (v here) do not have the prefix.
type ClassFoo( m_WorkVal1 : int, m_SubVal2 : int, v : int ) =
    // Note that v is used only in the constructor.
    let m_MainVal3 = m_WorkVal1 + m_SubVal2 + v

    // Properties that directly expose internal values use names without m_.
    member _.WorkVal1 = m_WorkVal1
    member _.SubVal2 = m_SubVal2
    member _.MainVal3 = m_MainVal3

    member _.foo() : unit =
        printfn "%d, %d, %d" m_WorkVal1 m_SubVal2 m_MainVal3
```

### 5.4 Method Arguments

Use camel case with a lowercase initial. If there is a reason to separate parts of a name, a name using `_` is also acceptable.

### 5.5 Values and Functions Inside Functions and Methods

Use camel case with a lowercase initial for values and functions defined inside functions or methods. If there is a reason to separate parts of a name, a name using `_` is also acceptable.

```fsharp
// Class names start with an uppercase letter.
type Foo() =
    // Method names start with an uppercase letter.
    // Arguments start with a lowercase letter.
    member _.FooFunc( arg01 : int ) =
        // Values inside a method start with a lowercase letter.
        let v1 = 0
        // Functions defined inside a method start with a lowercase letter.
        let rec loop ( cnt : int ) =
            printfn "cnt=%d" cnt
            if cnt < 10 then
                loop ( cnt + 1 )
        loop 0
```

### 5.6 Discriminated Unions

Use PascalCase for both the type name and case identifiers.

## 6. Constants

Define a value that is used repeatedly throughout the project as a constant. Although all non-`mutable` values in F# are constants in a broad sense, here "constant" specifically means a value commonly used throughout the project.

It is permissible to write a numeric literal directly in the program when the value is not expected to change or its intent is obvious. For example, there is little need to define a constant for the fact that a week has seven days.

Defining a constant is meaningful when the intent of the value needs to be clear or when the value may change in the future and every usage must then be updated.

Give a constant a name that shows the purpose or intent of the value. Constant names use uppercase words joined by `_`.

```fsharp
type FileType =
    | NORMAL = 0
    | READ_ONLY = 1
    | RANDOM = 2
```

For a standalone value that cannot be grouped, define a module for constant definitions and place the constants in it. Currently, a `Constants` module is defined in the `Haruka.Constants` namespace.

## 7. Namespaces and Modules

### 7.1 Namespace Declarations

Specify the namespace at the beginning of the source code. Do not specify multiple namespaces in one file. If the namespace changes, split the file. The namespaces to use are specified by the requirements.

In principle, do not use modules. The only exception is a source file that contains the `main` function, which is defined as a module.

For example, when using `Ns01.Ns001` as the namespace:

```fsharp
// mod001.fs
namespace Ns01.Ns001
type Class01() =
    member _.foo() = ()
```

```fsharp
// mod002.fs
namespace Ns01.Ns001
type Class02() =
    member _.goo() = ()
```

```fsharp
// main.fs
// The module name is the namespace plus Main.
module Ns01.Ns001.Main
let help() =
    printfn "help message"
[<EntryPoint>]
let main ( args : string[] ) : int =
    help()
    0
```

### 7.2 Referencing Namespaces

When using the .NET standard library, custom programs, or other libraries, declare the namespaces to use with `open` statements at the beginning of the file in principle. Do not repeatedly use full paths where library functionality is used.

For example, when using `Dictionary`, write:

```fsharp
open System.Collections.Generic
let d = Dictionary<int,int>()
```

Do not write:

```fsharp
let d = System.Collections.Generic.Dictionary<int,int>()
```

Of course, if names conflict and it is unavoidable, it is permissible to specify the path in the program to reference a module or feature.

When `open` paths share part of a path, write the shorter path first.

Write:

```fsharp
open System
open System.IO
open System.IO.MemoryMappedFiles
```

Do not write:

```fsharp
open System.IO.MemoryMappedFiles
open System.IO
open System
```

If the paths do not overlap, their order is arbitrary.

```fsharp
open System
open System.IO
open System.Collections
```

The following is also acceptable:

```fsharp
open System
open System.Collections
open System.IO
```

Write standard-library `open` statements first. Next, write other namespaces that are used, and finally write project-specific namespaces.

```fsharp
open System
open System.IO

open Xunit

open MyProject.data
```

## 8. Mutability and Loops

### 8.1 `mutable`

Avoid `mutable`, `ref`, and other mutable values as much as possible. In particular, eliminate temporary working variables as far as possible by using tail recursion, `fold`, and similar techniques.

Avoiding `mutable` naturally means that `while` loops are no longer used.

Arrays are mutable, but their use is permitted for performance reasons. They must not be used as a substitute for mutable variables. The following is an improper description that circumvents the intent of the convention:

```fsharp
let foo() : unit =
    let v = Array.zeroCreate<int> 1
    for i = 0 to 10 do
        v.[0] <- v.[0] + i
    printfn "%d" v.[0]
```

Do not do this. The same applies when using collections such as `Dictionary`; the issue is not limited to arrays.

However, for performance reasons, it is permissible to update values in arrays or collections and to set values one by one in them.

If a mutable variable is unavoidable, define a class or function that encapsulates it and limit its scope to that class or function.

### 8.2 Using `while`

Do not use `while` statements. Replace them with `for` statements, tail recursion, functions such as `Seq.iter`, or similar constructs.

```fsharp
// This form is not allowed.
let foo() : unit =
    let mutable flg = true
    while flg do
        let line = Console.In.ReadLine()
        if line = "" then
            flg <- false
        else
            printfn "%s" line

// Use tail recursion for processing that repeats until a condition is met.
let goo() : unit =
    let rec loop () : unit =
        let line = Console.In.ReadLine()
        if line <> "" then
            printfn "%s" line
            loop()
    loop()
```

### 8.3 Using `for`

For processing that repeats a predetermined number of times using an integer counter, prefer a `for` statement. Note that processing cannot be interrupted partway through; unlike C#, F# has no `break` statement.

The form `for i = 0 to 10000 do` can use only `int32` as the counter. This form can be used when the counter values fit within `int32` and a fixed number of repetitions is sufficient. Do not casually cast values such as `uint64` to `int32` and use them as the counter range.

```fsharp
// This program can work only when s and e are within the int32 range.
let foo( s : uint64 ) ( e : uint64 ) =
    for i = int32 s to int32 e do
        let v = uint64 i
        printfn "uint64 value:%d" v
```

The form `for i in 0UL .. 10000UL do` allows any numeric type for the counter value. Although functionally equivalent, do not write any of the following:

- `for i in [ 0UL .. 10000UL ] do`
- `for i in [| 0UL .. 10000UL |] do`
- `for i in seq { 0UL .. 10000UL } do`

These forms allocate unnecessary memory and degrade performance. Avoid constructing arrays or lists solely to iterate over a loop, but it is acceptable to use an array or list that has already been allocated for another reason.

If processing must exit partway through a repetition or must carry a processing result into the next repetition, use tail recursion.

### 8.4 Tail Recursion

When a `for` statement cannot be applied, perform repetition using tail recursion. This allows processing to exit partway through or carry a result into the next repetition.

Although the syntax can implement a closure using tail recursion, avoid it because it has significant performance problems.

```fsharp
open System.Collections.Immutable

// This form is not allowed.
let foo() : string[] =
    let rec loop () : string[] =
        [|
            let line = Console.In.ReadLine()
            if line <> "" then
                yield line
                yield! loop()
        |]
    loop()

// Depending on the required type, consider using .NET collections and
// making the processing somewhat procedural.
let goo() : ImmutableArray<string> =
    let v = ImmutableArray.CreateBuilder<string>()
    let rec loop () : ImmutableArray<string> =
        let line = Console.In.ReadLine()
        if line <> "" then
            v.Add line
            loop()
        else
            v.DrainToImmutable()
    loop()
```

Tail recursion cannot be used in a `task` workflow. The following processing causes a stack overflow. Although `async` is optimized, `task` must be used for asynchronous processing for performance reasons; therefore, tail-recursive repetition cannot be implemented in asynchronous processing.

```fsharp
let foo() : unit =
    let rec loop ( cnt : int ) : Task =
        task {
            if cnt < 100000 then
                do! Task.Delay 0
                do! loop( cnt + 1 )
        }
    let t = loop 0
    t.Wait()
```

When performing repetition inside a `task` workflow, consider whether a fixed-count `for` loop can be used or whether the loop can be converted to a sequence expression before the loop. If avoidance is impossible, use `PseudoSeq`.

Even when the call is not from a `task` workflow, do not define a tail-recursive function inside a `task` workflow because warning FS3511 is emitted.

```fsharp
// The loop function itself is unrelated to the task workflow, but
// the following form is not allowed because it causes a performance
// problem and emits warning FS3511.
let foo() : Task = task {
    let rec loop ( cnt : int ) ( s : int ) : int =
        if cnt < 10 then
            loop ( cnt + 1 ) ( s + cnt )
        else
            s
    let w = loop 0 0
    printfn "%d" w
}

// Defining the tail-recursive function outside the task workflow avoids the problem.
let goo() : Task =
    let rec loop ( cnt : int ) ( s : int ) : int =
        if cnt < 10 then
            loop ( cnt + 1 ) ( s + cnt )
        else
            s
    task {
        let w = loop 0 0
        printfn "%d" w
    }
```

### 8.5 Sequence Expressions

It is acceptable to use `Seq.iter`, `List.iter`, `Array.iter`, and similar functions such as `Seq.map` when the array, collection, or other target to traverse has already been provided. However, `Seq` is slower than `List` and `Array`, so use the module appropriate for the concrete type whenever possible.

```fsharp
let a = [| 0 .. 10 |]
// Use Array instead of Seq here.
a |> Seq.iter ( printfn "%d" )
```

As with `for`, avoid allocating arrays or lists each time solely to implement a fixed number of repetitions.

Among the functions in the `Seq` module, functions that return sequence expressions, such as `Seq.map`, are lazily evaluated. To prevent defects caused by execution at unpredictable times, do not return an unevaluated sequence expression as the return value of a function or method. Always convert it to an array or list and return that result.

The following processing tends to have an execution order that is counterintuitive. In particular, when there are side effects (such as `printfn` in `foo` in the example), it can cause defects due to execution order.

```fsharp
let foo ( cnt : int ) : int seq =
    seq { 0 .. cnt }
    |> Seq.map ( fun itr ->
        // This processing is not executed immediately.
        printfn "foo : %d" itr
        itr + 1
    )

let goo() : unit =
    // The printfn in foo is not executed while foo is being called.
    let s = foo 3
    printfn "goo"
    // The printfn in foo is executed inside the for loop.
    for itr in s do
        printfn "goo : %d" itr
```

Write it as follows. This ensures that all lazily evaluated processing is executed before `foo` returns, preventing unexpected execution order.

```fsharp
let foo ( cnt : int ) : int [] =
    seq { 0 .. cnt }
    |> Seq.map ( fun itr ->
        // Even though evaluation is lazy, it occurs before foo returns.
        printfn "foo : %d" itr
        itr + 1
    )
    |> Seq.toArray

let goo() : unit =
    // The printfn in foo is executed while foo is being called.
    let s = foo 3
    printfn "goo"
    for itr in s do
        printfn "goo : %d" itr
```

## 9. Function Composition

Actively use the forward pipeline operator and avoid assigning unnecessary names.

Example (comments omitted):

```fsharp
let r =
    [| 0 .. 9 |]
    |> Array.map ( (*) 2 )
    |> Array.sum
```

Avoid using short-lived names as follows:

```fsharp
let work1 = [| 0 .. 9 |]
let work2 = Array.map ( fun itr -> itr * 2 ) work1
let r = Array.sum work2
```

When designing classes, prefer calling static members over instance methods whenever possible, and consider how to make function composition usable.

Example:

```fsharp
type Person( m_First : string, m_Last : string ) =
    member _.First = m_First
    member _.Last = m_Last
    member _.GetFullName() = m_First + " " + m_Last
    static member GetFullName ( p : Person ) =
        p.First + " " + p.Last

let func() : unit =
    let p = Person( "abc", "cde" )
    // Calling an instance method.
    printfn "%s" ( p.GetFullName() )
    // Calling a static method (preferred).
    printfn "%s" ( Person.GetFullName p )
```

To make function composition usable, prefer un-tupled (curried) arguments, including for class methods.

Example:

```fsharp
// Tuple arguments. Do not use this except for overloads or other necessary cases.
let func1 ( a : int32, b : int32 ) : unit =
    a + b

// Un-tupled arguments. Use this form unless there is a special constraint.
let func2 ( a : int32 ) ( b : int32 ) : unit =
    a + b
```

## 10. Output Parameters

### 10.1 Retrieving Values from Collections

In F#, C# `out` parameters are optional. When omitted, the value is returned as a tuple, which makes it possible to avoid mutable variables.

When retrieving values from a collection, especially a `Dictionary`, do not use the following form:

```fsharp
let d = Dictionary<int, int>()
let mutable v = 0
if d.TryGetValue( 0, &v ) then // Do not use this form.
    printfn "%d" v
```

Use the following form instead:

```fsharp
let d = Dictionary<int, int>()
let r, v = d.TryGetValue( 0 )
if r then
    printfn "%d" v
```

This retrieves the value without using a mutable variable.

Also, do not use `ContainsKey` merely to test whether a value exists before retrieving it. Avoid this processing:

```fsharp
let d = Dictionary<int, int>()
if d.ContainsKey( 0 ) then
    printfn "%d" d.[0]
```

This performs the search twice and is wasteful.

### 10.2 Returning Values Through Arguments

In functions and methods, updating an array, collection, or other argument to return a value is not prohibited, but it is not desirable.

In particular, avoid requiring the caller to supply an argument solely to return a value. If the main purpose is to edit a function or collection as the result of processing, this may be unavoidable. Otherwise, return the processing result as the return value. It is permissible when unavoidable to avoid unnecessary memory allocation and improve processing efficiency.

## 11. Parallel Processing

### 11.1 Workflows

For time-consuming processing such as I/O or locking that has an asynchronous interface, use the asynchronous form. Do not use operations that clearly stop threads, such as locks, when no asynchronous interface is available. In particular, .NET `ReaderWriterLock` cannot be used.

Use a `task` workflow for asynchronous processing. Do not use `async`.

### 11.2 Locks

Whenever possible, use immutable objects and optimistic concurrency for synchronization. The `OptimisticLock` class can be used for optimistic concurrency; refer to its comments for usage.

If optimistic concurrency cannot be used—for example, copying an immutable object for update is a performance problem, or exclusive side effects must be applied to a non-immutable target or to a single file exclusively—consider .NET `SemaphoreSlim` or the `WorkingTaskQueue` and `TaskQueue` classes in the `Haruka.Commons` namespace. Refer to the comments of each class for usage.

Do not use the `lock` statement because it stops threads.

## 12. API Calls

In principle, do not call external functions through P/Invoke because this makes the code platform-dependent.

When using P/Invoke, note that the declaration syntax differs from C#.

For example, suppose the following C function is called:

```c
int GetNumber(int input, int* output)
{
    *output = input * 2;
    return 0;
}
```

The declaration on the F# side is:

```fsharp
[<DllImport("native.dll")>]
extern int GetNumber( int input, int* output )
```

In particular, note that the type of the second argument is `int*`, not a keyword such as `out` or `byref`.

## 13. Collections

### 13.1 Use Generic Types

Use generic collections with explicitly specified type names. Do not use collections that store values as `obj`.

### 13.2 Immutable and Concurrent Types

When a collection may be accessed concurrently, consider immutable or concurrent collection types.

## 14. Reflection and Code Quotations

The use of reflection and code quotations is absolutely prohibited. There are no permitted exceptions.

## 15. Attributes

It is acceptable to use attributes defined by libraries or the language specification. However, defining new attributes yourself is prohibited.

## 16. Exceptions

Use exceptions only for exceptional events that make it impossible to continue the program. Do not use them for events that are expected to occur. In particular, never use exceptions merely as a mechanism to exit a loop or similar construct.

The exceptions that should be thrown when an anomaly is detected are specified by the requirements.

When catching an exception, do not output the stack trace to logs or the console. When `task` or `async` workflows are used, the stack trace contains only the call history from the thread pool and does not provide useful information.

## 17. Memory Management

Minimize heap memory allocation whenever possible. However, note that using `Seq` excessively to avoid allocation can degrade performance. For temporary processing results, using an `Array` is generally the best choice even when garbage collection is considered.

Arrays have the problem that their values can be changed. If the scope is narrow, such as when an array is used only within a particular function, this is not usually a major problem. Lists are immutable but have poor memory usage efficiency, so use them carefully. Specifically, when using them in a wide scope such as a class member, consider lists in preference to arrays.

### 17.1 Byte Arrays

When allocating a working byte array, consider using `Haruka.Constants.PooledBuffer`.

### 17.2 `IDisposable`

When creating an instance of an object that implements `IDisposable` (such as a `Stream`) and disposing of it when its scope ends (for example, when leaving a function), use the `use` construct. Do not use the `using` function.

```fsharp
// Use this construct.
let foo() =
    use m = new MemoryStream()
    printfn "%d" m.Length

// Do not use this form.
let goo() =
    using ( new MemoryStream() ) ( fun m ->
        printfn "%d" m.Length
    )
```

### 17.3 Using Value Types

Consider making record types and discriminated unions value types when they satisfy all of the following conditions:

- They are small (approximately 128 bytes or less in memory).
- They are simple both semantically and in their implementation (for example, they have no complex methods).
- Their values have a short lifetime, except when used as part of a reference type.
- They do not have mutable members.
- There is no need for them to be reference types, such as when they are targets of CAS locking or are compared using reference equality.

Example:

```fsharp
// A value-type record.
[<Struct>]
type Record001 =
    {
        r001 : int;
        r002 : int;
    }
```

Do not make a type a value type if it has mutable members.

```fsharp
// This is not possible.
[<Struct>]
type ClassFoo( v : int ) =
    let mutable m_A = v
    member _.Add() : int =
        m_A <- m_A + 1
        m_A
```

However, this restriction does not apply if the type does not directly have a `mutable` value.

```fsharp
type ClassFoo() =
    let mutable m_A = 0
    member _.Add() : int =
        m_A <- m_A + 1
        m_A

// This is OK.
[<Struct>]
type WorkType = {
    f : ClassFoo;
    d : Dictionary< int, int >;
}

// This is also OK.
let struct( a, b ) = struct( ClassFoo(), Dictionary< int, int >() )
```

When a function returns multiple values, use a value-type tuple whenever possible.

```fsharp
// A value-type tuple is used to return a pair of values.
let foo ( a : int ) : struct( int * int ) =
    struct( a, a + 1 )

let goo () : unit =
    let struct( a, b ) = foo 0
    printfn "%d, %d" a b
```

Whenever possible, prefer `ValueOption` (or `voption`) over `Option`.

```fsharp
// Return an optional value using ValueOption.
let foo ( a : int ) : int voption =
    if a % 2 = 0 then
        ValueSome( a / 2 )
    else
        ValueNone
```

## 18. Exceptions for Test Cases

In product code, make every effort to write code that is idiomatic F# and appropriate for a functional language.

However, relax these restrictions somewhat for test cases. As long as the code is clear and concise, procedural descriptions such as mutable values and destructive updates to arrays are permitted.

Of course, avoid procedural descriptions when they can be written concisely using functional-language techniques.

