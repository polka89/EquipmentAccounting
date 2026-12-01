cmake_minimum_required(VERSION 3.20)
project(EquipmentNative LANGUAGES CXX)

add_library(EquipmentNative SHARED crc32.cpp crc32.h)
target_compile_features(EquipmentNative PRIVATE cxx_std_17)
target_compile_definitions(EquipmentNative PRIVATE EQUIPMENT_NATIVE_EXPORTS)
if(MSVC)
  target_compile_options(EquipmentNative PRIVATE /W4 /WX)
else()
  target_compile_options(EquipmentNative PRIVATE -Wall -Wextra -Werror)
endif()
set_target_properties(EquipmentNative PROPERTIES
  CXX_VISIBILITY_PRESET hidden
  RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/bin/$<CONFIG>"
  LIBRARY_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/bin/$<CONFIG>"
)
if(MSVC)
  set_property(TARGET EquipmentNative PROPERTY MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
endif()
