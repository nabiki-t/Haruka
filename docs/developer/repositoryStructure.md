# Repository Folder Structure

* `docs`: Stores documentation.
    * `users`: Stores documents such as user manuals intended for users.
    * `developer`: Stores instructions for developers, such as coding conventions. Do not modify these documents.
* `products`: Stores product code. Only programs stored in this folder are released as finished products.
    * `GenConfRW`: A program that automatically generates code for reading and writing XML data.
    * `Constants`: Defines common functionality and constants. This project must be built before `GenConfRW`.
    * `Commons`: A shared library that defines common functionality.
    * `TargetDevice`: A project that creates `TargetDevice.exe`, which implements the functionality of an iSCSI target device.
    * `BlockDeviceLU`: A shared library that implements block device LU functionality. Primarily used by `TargetDevice.exe`.
    * `SimpleMedia`: A shared library that provides relatively simple media input/output functionality. Primarily used by `TargetDevice.exe`.
    * `VHDXMedia`: A shared library that provides VHDX file input/output functionality. Primarily used by `TargetDevice.exe`.
    * `Controller`: A project that creates `Controller.exe`.
    * `Client`: A project that creates `Client.exe`, which implements CUI client functionality.
    * `ClientGUI`: A project that creates `ClientGUI.exe`, which implements GUI client functionality.
* `tests`: Stores test code. Programs in this folder are not included in the release.
    * `TestCommon`: Contains common functionality for test cases.
    * `UT_ConfRW`: Unit test cases for code in the `GenConfRW` project.
    * `UT_Common`: Unit test cases for code in the `Constants` and `Commons` projects.
    * `UT_TargetDevice`: Unit test cases for code in the `TargetDevice` project.
    * `UT_BlockDeviceLU`: Unit test cases for code in the `BlockDeviceLU` project.
    * `UT_Media`: Unit test cases for code in the `SimpleMedia` project.
    * `UT_VHDXMedia`: Unit test cases for code in the `VHDXMedia` project.
    * `UT_Controller`: Unit test cases for code in the `Controller` project.
    * `UT_Client`: Unit test cases for code in the `Client` project.
    * `IT_ISCSI`: Contains test cases equivalent to integration tests for verifying iSCSI-level functionality.
    * `IT_SCSI`: Contains test cases equivalent to integration tests for verifying SCSI-level functionality.
    * `IT_Client`: Contains test cases equivalent to integration tests for client functionality.

# Solution Folder Structure

In the Visual Studio Solution Explorer, the structure is as follows:

* `01 Solution Items`: Contains miscellaneous files.
* `02 Product`: Corresponds to the `products` folder in the repository.
* `03 Test`: Corresponds to the `tests` folder in the repository.

# Executable Program Structure

Haruka consists primarily of the following four executable programs:

* `Client.exe`
* `ClientGUI.exe`
* `Controller.exe`
* `TargetDevice.exe`

`Client.exe` and `ClientGUI.exe` implement client functionality that provides users with an interface for interacting with the system. Aside from the difference between CUI and GUI, both provide the same functionality. Clients connect to `Controller.exe` over TCP and send requests to `Controller.exe`, such as configuration change requests and start/stop requests.

Based on the defined configuration information, `Controller.exe` starts either a single `TargetDevice.exe` or multiple `TargetDevice.exe` instances and monitors their operation. It also receives requests from clients and forwards them to `TargetDevice.exe`.

`TargetDevice.exe` implements the functionality of an iSCSI target device. It opens a TCP port and communicates with iSCSI initiators in accordance with the iSCSI protocol. It also performs processing in response to requests received from `Controller.exe`. Note that `Controller.exe` and `TargetDevice.exe` communicate via anonymous pipes.

# About GenConfRW

For processing that takes XML data as input, validates the input, and converts it to an internal representation, `GenConfRW.exe` automatically generates source code based on a definition file.

The input files used by `GenConfRW.exe` are the `*.xml` files stored under the `products/Commons/IODataTypes` folder. The source code generated from these XML files is stored as `*.fs` files in the same folder.

Similarly, for `UT_ConfRW`, which consists of test cases for verifying the operation of `GenConfRW.exe`, definition XML files and automatically generated F# source code are stored under the `tests/UT_ConfRW/ConfRW` folder.

`GenConfRW.exe` is implemented so that constants can be referenced within definition files. Therefore, when automatically generating source code with `GenConfRW.exe`, `Constants.dll` provided by the `Constants` project is required.

Note: If the XML in a definition file is modified, it is recommended to delete the automatically generated source code and then rebuild.
