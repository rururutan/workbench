cmake_minimum_required(VERSION 3.15)

project(make_rhythm_rom LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

set(ROM_HEADER_URL
    https://raw.githubusercontent.com/nukeykt/YM2608-LLE/main/fmopna_rom.h
)
set(ROM_HEADER_PATH
    ${CMAKE_CURRENT_SOURCE_DIR}/src/fmopna_rom.h
)

file(MAKE_DIRECTORY ${CMAKE_CURRENT_SOURCE_DIR}/src)

add_custom_command(
    OUTPUT ${ROM_HEADER_PATH}
    COMMAND curl -L -o ${ROM_HEADER_PATH} ${ROM_HEADER_URL}
    COMMENT "Downloading fmopna_rom.h"
    VERBATIM
)

add_custom_target(
    download_rom_header
    DEPENDS ${ROM_HEADER_PATH}
)

add_executable(make_rhythm_rom
    src/make_rhythm_rom.cpp
    ${ROM_HEADER_PATH}
)

add_dependencies(make_rhythm_rom download_rom_header)

target_include_directories(make_rhythm_rom PRIVATE src)
