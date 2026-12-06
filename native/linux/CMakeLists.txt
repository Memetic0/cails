cmake_minimum_required(VERSION 3.20)
project(cails_linux C)

set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)

add_library(cails_linux STATIC
    cails_linux.c
)

target_include_directories(cails_linux PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})
target_compile_options(cails_linux PRIVATE -O2 -Wall -Wextra -Werror)
