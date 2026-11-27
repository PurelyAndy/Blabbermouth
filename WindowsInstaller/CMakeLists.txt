cmake_minimum_required(VERSION 3.20)
project(BlabbermouthInstaller LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_WIN32_EXECUTABLE ON)

if(NOT EXISTS "${CMAKE_CURRENT_SOURCE_DIR}/Payload.zip")
  message(FATAL_ERROR "Build Payload.zip from the win-x64 publish folder before configuring")
endif()

add_executable(BlabbermouthInstaller WIN32 Installer.cpp Installer.rc)
target_compile_definitions(BlabbermouthInstaller PRIVATE UNICODE _UNICODE)

add_executable(BlabbermouthUpdater WIN32 Updater.cpp)
target_compile_definitions(BlabbermouthUpdater PRIVATE UNICODE _UNICODE)
