# Guidelines and Precautions for Creating Test Cases

## Scope and Coverage

- Collectively, the test cases must cover every line in the function under test.
- If conditional branches or boundary values exist, all corresponding conditions must be covered.
- Only the specified function is the test target. Functions called by it are out of scope; separate test cases will be created for those functions.
- Thoroughly review the created test cases to ensure that limit values, boundary values, and all relevant condition patterns for conditional branches are covered, with no omissions.

## Language, Framework, and Reporting

- Write the test cases in F#.
- Use xUnit as the test framework.
- Regardless of any other instructions or conventions, write comments for added test cases in Japanese.
- In your response, provide a consolidated list summarizing the test cases that were created.

## Verification of Results

- For cases where an exception is expected, verify that the thrown exception is the expected one.
- For cases that return a value, verify that the return value is as expected.
- For cases that update data, verify that the updated data is as expected.
- When verifying return values or data updates, use test data that makes failures or lack of processing clearly detectable. For example, when testing processing that sets an array element to `0`, initialize the array with nonzero values beforehand.
- Do not create test cases that can pass even when a bug or other defect prevents the intended processing from being executed.

## Reuse of Tests and Shared Code

- For test cases that perform nearly identical processing, consolidate them using `InlineData` or `MemberData`, provided this does not make the tests overly complex.
- Logic required by test cases and likely to be used commonly is defined in the `TestCommon` project. Actively use any available functionality.
- For definitions or functions used by multiple test cases, create them as member functions of the relevant class or as definitions in the `TestCommon` project, according to the appropriate scope of sharing.
- Product-wide common functionality is defined in various places in the `Commons` project. Actively use any available functionality.
- Product code refers to code in projects under the solution’s `02 Product` folder. Product code that already has unit tests may also be used in unit test code.

## Test Code Style and Build Quality

- Keep the processing in test cases clear and concise.
- Product code is written to be as idiomatic F# as possible—that is, more appropriate for a functional language. However, some of these constraints may be relaxed in test cases.
  - As long as the code remains clear and concise, mutable values and destructive updates to arrays are permitted.
  - If a concise functional-style implementation is possible, that is preferable.
- If the build detects any errors, all of them must be resolved. All warnings must also be resolved.
- Each test case should, as far as possible, verify only one aspect. If multiple aspects need to be verified, create a separate test case for each aspect.

## Edge Cases and Possible Product Defects

- Where such inputs are possible, also verify behavior when excessively large or small values that cause digit overflow or overflow are supplied.
- If the function’s implementation or intent suggests that there is clearly incorrect processing, point out the issue and correct the relevant processing.

## Environment Independence and Test Isolation

- Avoid tests that depend on the execution environment.
- For environment-dependent test cases, check the execution environment. If the environment is unsupported, skip the test case using `Assert.Skip` or an equivalent method.
- Implement test cases so that each can be executed independently.
- Do not make any assumptions about whether other test cases are executed or about their execution order.
- Prevent conflicts over shared resources, such as files or TCP port numbers.

## `PooledBuffer` Considerations

- `PooledBuffer` is a feature that caches and reuses buffers.
- If the product code contains missing initialization, tests may pass or fail depending on the test execution order or whether multiple test cases are run together.
- If unexpected dependencies or conflicts appear between test cases that should be unrelated, check how `PooledBuffer` is being used.

## Parallel Execution and Resource Usage

- Test cases are currently configured to run in parallel.
- This can cause peak memory usage of approximately 60 GB and CPU utilization to reach 100%, creating a substantial load.
- Depending on the machine’s processing capability and available resources, processing may terminate abnormally and cause test cases to fail, so exercise caution.
