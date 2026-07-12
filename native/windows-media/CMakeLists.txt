cmake_minimum_required(VERSION 3.20)
project(PhoneCamVCam LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# User-mode Media Foundation virtual camera DLL. Requires the Windows 11 SDK
# (mfsensorgroup.lib provides MFCreateVirtualCamera). See
# docs/WINDOWS_VIRTUAL_CAMERA.md for the full build/registration flow.
add_library(PhoneCamVCam SHARED
    src/dllmain.cpp
    src/VCamApi.cpp
    src/FrameQueue.cpp
)

target_include_directories(PhoneCamVCam PRIVATE src)

target_link_libraries(PhoneCamVCam PRIVATE
    mfplat mf mfuuid mfsensorgroup ole32 oleaut32 ksuser
)

target_compile_definitions(PhoneCamVCam PRIVATE UNICODE _UNICODE)

# Export the C ABI (PhoneCam_VCam_*) consumed by PhoneCam.VirtualCamera via P/Invoke.
set_target_properties(PhoneCamVCam PROPERTIES
    WINDOWS_EXPORT_ALL_SYMBOLS ON
    OUTPUT_NAME "PhoneCamVCam"
)
