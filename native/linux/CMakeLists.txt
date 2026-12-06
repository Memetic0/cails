cmake_minimum_required(VERSION 3.20)
project(cails_linux C)

set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)

find_package(PkgConfig REQUIRED)
pkg_check_modules(WEBKIT2GTK REQUIRED IMPORTED_TARGET webkit2gtk-4.1 gtk+-3.0)

add_library(cails_linux STATIC
    cails_linux.c
    cails_linux_webview.c
    cails_linux_desktop.c
)

target_include_directories(cails_linux PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})
target_link_libraries(cails_linux PUBLIC PkgConfig::WEBKIT2GTK)
target_compile_options(cails_linux PRIVATE -O2 -Wall -Wextra -Werror)
