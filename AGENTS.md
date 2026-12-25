# Coding Agent Instructions

## Project

### Overview

A software implementation of an iSCSI target.

### Technologies Used

Uses .NET 10.
Development must rely exclusively on features provided by the .NET standard library.

## Rules

### Folder and Module Structure

Refer to [Repository Structure](docs/developer/repositoryStructure.md).

### Coding Standards

Refer to [Coding Standards](docs/developer/codingStandards.md).

### Test Cases

Refer to [Test Cases](docs/developer/testCases.md).

### Prohibitions

- Do not add any new libraries outside of the .NET standard library (with the exception of those already in use). The introduction of external modules via NuGet is also prohibited.
- Do not modify the Git repository; no changes may be committed.

## Verification and Reporting

- After making a fix, create test cases to verify the affected areas.
- Any compilation errors or warnings resulting from a build must be fully resolved.
- After implementing changes, execute the test cases and ensure that all tests pass.
- Provide a detailed report explaining the purpose and content of any modifications made.
