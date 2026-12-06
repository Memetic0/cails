cmake_minimum_required(VERSION 3.20)
project(cails_macos OBJC)

set(CMAKE_OSX_ARCHITECTURES "arm64;x86_64" CACHE STRING "Build universal archive for Apple Silicon and Intel")

add_library(cails_macos STATIC
    cails_macos.m
    cails_macos_desktop.m
)
target_include_directories(cails_macos PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})
target_compile_options(cails_macos PRIVATE -O2 -fobjc-arc -Wall -Wextra -Werror)

add_library(cails_macos_shared SHARED
    cails_macos.m
    cails_macos_desktop.m
)
set_target_properties(cails_macos_shared PROPERTIES OUTPUT_NAME "cails_macos")
target_include_directories(cails_macos_shared PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})
target_compile_options(cails_macos_shared PRIVATE -O2 -fobjc-arc -Wall -Wextra -Werror)
target_link_libraries(cails_macos_shared PRIVATE "-framework AppKit" "-framework WebKit" "-framework Foundation")
