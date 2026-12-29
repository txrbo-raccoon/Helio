# Helio tasks. Run `make` or `make help` for the list.
# Needs the .NET SDK; `make sdl` also needs git and CMake (and on Windows, Visual Studio's C++ tools).

CONFIG    ?= Release
NUGET_OUT ?= artifacts/nuget
RID       ?=

# pinned SDL releases, the ones shipped under Helio.Rendering/runtimes
SDL_VERSION   ?= 2.32.10
TTF_VERSION   ?= 2.24.0
IMAGE_VERSION ?= 2.8.12

SDL_BUILD  ?= build/sdl
SDL_PREFIX := $(SDL_BUILD)/prefix

# host platform -> NuGet runtime identifier and native file names, as SdlLibraries resolves them
UNAME := $(shell uname -s)
ifneq (,$(findstring Linux,$(UNAME)))
  HOST_RID  := linux-x64
  SDL_LIBS  := lib/libSDL2-2.0.so.0 lib/libSDL2_ttf-2.0.so.0 lib/libSDL2_image-2.0.so.0
  # dependents find SDL2 next to themselves
  SDL_RPATH := -DCMAKE_INSTALL_RPATH='$$ORIGIN'
else ifneq (,$(findstring Darwin,$(UNAME)))
  HOST_RID  := osx-arm64
  SDL_LIBS  := lib/libSDL2-2.0.0.dylib lib/libSDL2_ttf-2.0.0.dylib lib/libSDL2_image-2.0.0.dylib
  SDL_RPATH := -DCMAKE_INSTALL_RPATH=@loader_path -DCMAKE_OSX_ARCHITECTURES=arm64
else
  HOST_RID  := win-x64
  SDL_LIBS  := bin/SDL2.dll bin/SDL2_ttf.dll bin/SDL2_image.dll
  SDL_RPATH := -A x64
endif

PUBLISH_RID ?= $(if $(RID),$(RID),$(HOST_RID))
NATIVE_DIR  ?= Helio.Rendering/runtimes/$(HOST_RID)/native

CMAKE_FLAGS := -DCMAKE_BUILD_TYPE=Release -DCMAKE_INSTALL_PREFIX=$(abspath $(SDL_PREFIX)) \
               -DCMAKE_PREFIX_PATH=$(abspath $(SDL_PREFIX)) $(SDL_RPATH) \
               -DCMAKE_POLICY_VERSION_MINIMUM=3.5
# the policy minimum lets CMake 4 configure the vendored FreeType, which still asks for CMake < 3.5

.PHONY: help build test run designer pos bench publish nuget nuget-android sdl sdl-android sdl-clean clean

help:
	@echo "make build      	 build the solution ($(CONFIG))"
	@echo "make test       	 run the xunit tests"
	@echo "make run        	 run the sample app"
	@echo "make designer   	 run Balloon, the layout designer (FILE=path/to/Layout.helio.xml to open one)"
	@echo "make pos        	 run the HelioPos sample"
	@echo "make bench      	 run the frame-time benchmark"
	@echo "make publish    	 NativeAOT publish of the sample app for $(PUBLISH_RID) (RID=... to change)"
	@echo "make nuget      	 pack every Helio package into $(NUGET_OUT)"
	@echo "make nuget-android  pack Helio.Android next to them (needs the android workload; ANDROID_HOME=$(ANDROID_HOME))"
	@echo "make sdl        	 clone SDL2 $(SDL_VERSION), SDL2_ttf $(TTF_VERSION) and SDL2_image $(IMAGE_VERSION), build them and copy them to $(NATIVE_DIR)"
	@echo "make sdl-android 	 build the same libraries for Android (ANDROID_ABI=$(ANDROID_ABI)) with the NDK in ANDROID_NDK_HOME"
	@echo "make sdl-clean  	 delete the SDL sources and build ($(SDL_BUILD))"
	@echo "make clean      	 dotnet clean, plus $(NUGET_OUT)"

build:
	dotnet build Helio.sln -c $(CONFIG)

test:
	dotnet test Tests/Helio.Tests

run:
	dotnet run --project Tests/SampleHelioApp

designer:
	dotnet run --project Application/Helio.Balloon -- $(FILE)

pos:
	dotnet run --project Samples/HelioPos

bench:
	dotnet run --project Tests/PosBenchmark -c Release

# PublishAot comes from the csproj: on the command line it reaches the netstandard2.0 generator and fails with NETSDK1207
publish:
	dotnet publish Tests/SampleHelioApp -c Release -r $(PUBLISH_RID) -o artifacts/publish/$(PUBLISH_RID)

# a stale package of the same version would hide the new one in this folder
nuget:
	rm -f $(NUGET_OUT)/Helio.*.nupkg
	dotnet pack Helio.sln -c Release -o $(NUGET_OUT)
	@echo "Packages in $(NUGET_OUT). Bump <Version> in Directory.Build.props before re-publishing: NuGet caches each version."

nuget-android:
	rm -f $(NUGET_OUT)/Helio.Android.*.nupkg
	dotnet pack Helio.Android -c Release -p:AndroidSdkDirectory=$(ANDROID_HOME) -o $(NUGET_OUT)

sdl: $(SDL_BUILD)/src/SDL $(SDL_BUILD)/src/SDL_ttf $(SDL_BUILD)/src/SDL_image
	cmake -S $(SDL_BUILD)/src/SDL -B $(SDL_BUILD)/build-sdl $(CMAKE_FLAGS) -DSDL_SHARED=ON -DSDL_STATIC=OFF -DSDL_TEST=OFF
	cmake --build $(SDL_BUILD)/build-sdl --config Release --parallel
	cmake --install $(SDL_BUILD)/build-sdl --config Release
	# FreeType vendored and linked in, no HarfBuzz
	cmake -S $(SDL_BUILD)/src/SDL_ttf -B $(SDL_BUILD)/build-ttf $(CMAKE_FLAGS) -DSDL2TTF_VENDORED=ON -DSDL2TTF_HARFBUZZ=OFF -DSDL2TTF_SAMPLES=OFF
	cmake --build $(SDL_BUILD)/build-ttf --config Release --parallel
	cmake --install $(SDL_BUILD)/build-ttf --config Release
	# core formats through stb, without the AVIF/JXL/TIFF/WebP dependencies
	cmake -S $(SDL_BUILD)/src/SDL_image -B $(SDL_BUILD)/build-image $(CMAKE_FLAGS) -DSDL2IMAGE_VENDORED=OFF -DSDL2IMAGE_BACKEND_STB=ON \
		-DSDL2IMAGE_AVIF=OFF -DSDL2IMAGE_JXL=OFF -DSDL2IMAGE_TIF=OFF -DSDL2IMAGE_WEBP=OFF -DSDL2IMAGE_SAMPLES=OFF -DSDL2IMAGE_TESTS=OFF
	cmake --build $(SDL_BUILD)/build-image --config Release --parallel
	cmake --install $(SDL_BUILD)/build-image --config Release
	mkdir -p $(NATIVE_DIR)
	# -L: the installed .so names are symlinks to the versioned files
	for lib in $(SDL_LIBS); do cp -L $(SDL_PREFIX)/$$lib $(NATIVE_DIR)/; done
ifeq ($(HOST_RID),osx-arm64)
	for lib in $(SDL_LIBS); do codesign --force --sign - $(NATIVE_DIR)/$$(basename $$lib); done
endif
	@echo "SDL libraries for $(HOST_RID) are in $(NATIVE_DIR)"

# Android ABI -> NuGet runtime identifier and clang target
ANDROID_ABI      ?= arm64-v8a
ANDROID_RID      := $(if $(filter x86_64,$(ANDROID_ABI)),android-x64,android-arm64)
ANDROID_TRIPLE   := $(if $(filter x86_64,$(ANDROID_ABI)),x86_64,aarch64)-linux-android
ANDROID_API      ?= 24
ANDROID_NDK_HOME ?= /opt/android-ndk
ANDROID_BUILD    := $(SDL_BUILD)/$(ANDROID_RID)
ANDROID_PREFIX   := $(abspath $(ANDROID_BUILD)/prefix)
ANDROID_NATIVE   := Helio.Rendering/runtimes/$(ANDROID_RID)/native
# the NDK toolchain only searches its sysroot unless FIND_ROOT_PATH says otherwise
ANDROID_FLAGS    := -DCMAKE_TOOLCHAIN_FILE=$(ANDROID_NDK_HOME)/build/cmake/android.toolchain.cmake -DANDROID_ABI=$(ANDROID_ABI) \
                    -DANDROID_PLATFORM=android-$(ANDROID_API) -DCMAKE_BUILD_TYPE=Release -DCMAKE_INSTALL_PREFIX=$(ANDROID_PREFIX) \
                    -DCMAKE_FIND_ROOT_PATH=$(ANDROID_PREFIX) -DCMAKE_POLICY_VERSION_MINIMUM=3.5
JOBS             ?= 6

sdl-android: $(SDL_BUILD)/src/SDL $(SDL_BUILD)/src/SDL_ttf $(SDL_BUILD)/src/SDL_image
	cmake -S $(SDL_BUILD)/src/SDL -B $(ANDROID_BUILD)/sdl $(ANDROID_FLAGS) -DSDL_SHARED=ON -DSDL_STATIC=OFF -DSDL_TEST=OFF
	cmake --build $(ANDROID_BUILD)/sdl --parallel $(JOBS)
	cmake --install $(ANDROID_BUILD)/sdl
	cmake -S $(SDL_BUILD)/src/SDL_ttf -B $(ANDROID_BUILD)/ttf $(ANDROID_FLAGS) -DSDL2TTF_VENDORED=ON -DSDL2TTF_HARFBUZZ=OFF -DSDL2TTF_SAMPLES=OFF
	cmake --build $(ANDROID_BUILD)/ttf --parallel $(JOBS)
	cmake --install $(ANDROID_BUILD)/ttf
	cmake -S $(SDL_BUILD)/src/SDL_image -B $(ANDROID_BUILD)/image $(ANDROID_FLAGS) -DSDL2IMAGE_VENDORED=OFF -DSDL2IMAGE_BACKEND_STB=ON \
		-DSDL2IMAGE_AVIF=OFF -DSDL2IMAGE_JXL=OFF -DSDL2IMAGE_TIF=OFF -DSDL2IMAGE_WEBP=OFF -DSDL2IMAGE_SAMPLES=OFF -DSDL2IMAGE_TESTS=OFF
	cmake --build $(ANDROID_BUILD)/image --parallel $(JOBS)
	cmake --install $(ANDROID_BUILD)/image
	mkdir -p $(ANDROID_NATIVE)
	$(ANDROID_NDK_HOME)/toolchains/llvm/prebuilt/*/bin/clang --target=$(ANDROID_TRIPLE)$(ANDROID_API) -shared -O2 \
		-Wl,-soname,libmain.so -Wl,-z,max-page-size=16384 Helio.Android/main.c -o $(ANDROID_NATIVE)/libmain.so
	for lib in SDL2 SDL2_ttf SDL2_image; do \
		$(ANDROID_NDK_HOME)/toolchains/llvm/prebuilt/*/bin/llvm-strip --strip-unneeded $(ANDROID_PREFIX)/lib/lib$$lib.so -o $(ANDROID_NATIVE)/lib$$lib.so || exit 1; done
	@echo "SDL libraries for $(ANDROID_RID) are in $(ANDROID_NATIVE)"

$(SDL_BUILD)/src/SDL:
	git clone --depth 1 --branch release-$(SDL_VERSION) https://github.com/libsdl-org/SDL.git $@

# the vendored FreeType is a submodule
$(SDL_BUILD)/src/SDL_ttf:
	git clone --depth 1 --branch release-$(TTF_VERSION) --recurse-submodules --shallow-submodules https://github.com/libsdl-org/SDL_ttf.git $@

$(SDL_BUILD)/src/SDL_image:
	git clone --depth 1 --branch release-$(IMAGE_VERSION) https://github.com/libsdl-org/SDL_image.git $@

sdl-clean:
	rm -rf $(SDL_BUILD)

clean:
	dotnet clean Helio.sln -c $(CONFIG)
	rm -rf $(NUGET_OUT)
