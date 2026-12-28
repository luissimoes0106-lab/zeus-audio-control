cmake_minimum_required(VERSION 3.16)
project(rnnoise C)

# Vendored RNNoise (BSD-3-Clause, see COPYING) built as a shared library
# for the ZEUS Smart Voice AI noise reduction stage. The default model is
# compiled in (src/rnn_data.c); no model file is needed at runtime.
add_library(rnnoise SHARED
    src/celt_lpc.c
    src/denoise.c
    src/kiss_fft.c
    src/pitch.c
    src/rnn.c
    src/rnn_data.c
    src/rnn_reader.c)
target_include_directories(rnnoise PUBLIC include PRIVATE src)
target_compile_definitions(rnnoise PRIVATE RNNOISE_BUILD DLL_EXPORT)
if(NOT MSVC)
    target_link_libraries(rnnoise PRIVATE m)
endif()
