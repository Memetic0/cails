cmake_minimum_required(VERSION 3.20)
project(cails_macos OBJC)

set(CMAKE_OSX_ARCHITECTURES "arm64;x86_64" CACHE STRING "Build universal archive for Apple Silicon and Intel")

add_library(cails_macos STATIC
    cails_macos.m
)

target_include_directories(cails_macos PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})
target_compile_options(cails_macos PRIVATE -O2 -fobjc-arc -Wall -Wextra -Werror)
