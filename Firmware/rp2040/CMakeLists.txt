# PerceptBot D3 RP2040 firmware.
#  Robot build (needs the Pico SDK):  PICO_SDK_PATH=... cmake -S Firmware/rp2040 -B build-fw && cmake --build build-fw
#  Host tests (no SDK):               cmake -S Firmware/rp2040 -B build-host -DPERCY_HOST_TESTS=ON && ctest --test-dir build-host
#  Host tests without CMake:          make -C Firmware/rp2040 -f Makefile.host test
cmake_minimum_required(VERSION 3.13)
option(PERCY_HOST_TESTS "Build the host-side unit tests instead of the firmware" OFF)

set(CORE_SOURCES src/core/uart_codec.c src/core/safety.c src/core/motor_pi.c src/core/servo_guard.c
                 src/core/config_table.c src/core/sensors.c)

if(PERCY_HOST_TESTS)
  project(percy_fw_host C)
  set(CMAKE_C_STANDARD 11)
  enable_testing()
  add_library(percy_core STATIC ${CORE_SOURCES})
  target_include_directories(percy_core PUBLIC include)
  target_compile_options(percy_core PRIVATE -Wall -Wextra -Werror)
  find_library(MATH_LIB m)
  if(MATH_LIB)
    target_link_libraries(percy_core PUBLIC ${MATH_LIB})
  endif()
  foreach(t test_uart_codec test_safety)
    add_executable(${t} tests/${t}.c)
    target_link_libraries(${t} percy_core)
  endforeach()
  add_executable(test_loop tests/test_loop.c tests/hw_fake.c src/loop.c)
  target_include_directories(test_loop PRIVATE src)
  target_link_libraries(test_loop percy_core)
  add_test(NAME uart_golden_vectors COMMAND test_uart_codec ${CMAKE_CURRENT_SOURCE_DIR}/../../Protocol/uart_vectors.json)
  add_test(NAME safety_veto COMMAND test_safety)
  add_test(NAME loop_smoke COMMAND test_loop)
  return()
endif()

include($ENV{PICO_SDK_PATH}/external/pico_sdk_import.cmake)
project(percy_fw C CXX ASM)
set(CMAKE_C_STANDARD 11)
pico_sdk_init()

add_executable(percy_fw src/main.c src/loop.c src/hw/hw_pico.c ${CORE_SOURCES})
target_include_directories(percy_fw PRIVATE include src src/hw)
pico_generate_pio_header(percy_fw ${CMAKE_CURRENT_LIST_DIR}/src/hw/ws2812.pio)
target_link_libraries(percy_fw pico_stdlib hardware_pwm hardware_i2c hardware_spi hardware_adc hardware_uart hardware_pio)
pico_enable_stdio_usb(percy_fw 1)   # USB CDC for debug logs; UART0 is the Pi link
pico_enable_stdio_uart(percy_fw 0)
pico_add_extra_outputs(percy_fw)    # .uf2 for drag-and-drop flashing
