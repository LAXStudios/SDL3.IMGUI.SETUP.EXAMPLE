using System;
using System.Numerics;
using Hexa.NET.SDL3;
using Hexa.NET.ImGui;
using Hexa.NET.ImGui.Backends.SDL3;

// Simplification for Readability
using SDLEvent = Hexa.NET.SDL3.SDLEvent;
using SDLGPUCommandBuffer = Hexa.NET.ImGui.Backends.SDL3.SDLGPUCommandBuffer;
using SDLGPURenderPass = Hexa.NET.SDL3.SDLGPURenderPass;

namespace SDL3.IMGUI.SETUP.EXAMPLE;

internal static unsafe class Program
{
	private static void Main(string[] args)
	{
		if (!SDL.Init(SDLInitFlags.Video | SDLInitFlags.Gamepad))
		{
			Console.WriteLine($"SDL init failed!\n Error: SDL_Init(): {SDL.GetErrorS()}");
			return;
		}
		
		float mainScale = SDL.GetDisplayContentScale(SDL.GetPrimaryDisplay());

		var windowFlags =
			SDLWindowFlags.Resizable |
			SDLWindowFlags.Hidden |
			SDLWindowFlags.HighPixelDensity;

		var rawWindow = SDL.CreateWindow(
			"Dear ImGui SDL3+SDL_GPU example",
			(int)(1280 * mainScale),
			(int)(720 * mainScale),
			windowFlags);

		if (rawWindow == null)
		{
			Console.WriteLine($"Error: SDL_CreateWindows(): {SDL.GetErrorS()}");
			return;
		}
		
		SDL.SetWindowPosition(rawWindow, (int)SDL.SDL_WINDOWPOS_CENTERED_MASK, 
			(int)SDL.SDL_WINDOWPOS_CENTERED_MASK);
		SDL.ShowWindow(rawWindow);

		var rawDevice = SDL.CreateGPUDevice(
			SDLGPUShaderFormat.Spirv |
			SDLGPUShaderFormat.Dxil |
			SDLGPUShaderFormat.Metallib,
			true, (byte*)null);

		if (rawDevice == null)
		{
			Console.WriteLine($"Error: SDL_CreateGPUDevice(): {SDL.GetErrorS()}");
			return;
		}

		if (!SDL.ClaimWindowForGPUDevice(rawDevice, rawWindow))
		{
			Console.WriteLine($"Error: SDL_ClaimWindowForGPUDevice(): {SDL.GetErrorS()}");
		}

		SDL.SetGPUSwapchainParameters(
			rawDevice,
			rawWindow,
			SDLGPUSwapchainComposition.Sdr,
			SDLGPUPresentMode.Mailbox); //TODO: was ist MailBox?

		// ImGui
		ImGuiContextPtr imGuiContext = ImGui.CreateContext();
		ImGui.SetCurrentContext(imGuiContext);
		
		ImGuiIOPtr io = ImGui.GetIO();
		io.ConfigFlags |= 
			ImGuiConfigFlags.NavEnableKeyboard | 
			ImGuiConfigFlags.NavEnableGamepad | 
			ImGuiConfigFlags.DockingEnable |
			ImGuiConfigFlags.ViewportsEnable;
		
		// Style
		ImGui.StyleColorsDark();
		var style = ImGui.GetStyle();
		style.ScaleAllSizes(mainScale);
		style.FontScaleDpi = mainScale;
		io.ConfigDpiScaleFonts = true;
		io.ConfigDpiScaleViewports = true;

		if ((io.ConfigFlags & ImGuiConfigFlags.ViewportsEnable) != 0)
		{
			style.WindowRounding = 0.0f;
			style.Colors[(int)ImGuiCol.WindowBg].W = 1.0f;
		}
		
		ImGuiImplSDL3.SetCurrentContext(imGuiContext);
		ImGuiImplSDL3.InitForSDLGPU((Hexa.NET.ImGui.Backends.SDL3.SDLWindow*)rawWindow);
		

		var initInfo = new ImGuiImplSDLGPU3InitInfo
		{
			Device = (Hexa.NET.ImGui.Backends.SDL3.SDLGPUDevice*)rawDevice,
			ColorTargetFormat =
				(int)SDL.GetGPUSwapchainTextureFormat(rawDevice, rawWindow),
			MSAASamples = (int)SDLGPUSampleCount.Samplecount1
		};
		ImGuiImplSDL3.SDLGPU3Init(&initInfo); 
		
		// Main Loop
		var clearColor = new Vector4(0.129f, 0.145f, 0.160f, 1.0f);
		bool done = false;

		while (!done)
		{
			// Event Handling
			SDLEvent sdlEvent;
			while (SDL.PollEvent(&sdlEvent))
			{
				ImGuiImplSDL3.ProcessEvent((Hexa.NET.ImGui.Backends.SDL3.SDLEvent*) &sdlEvent);
				
				if (sdlEvent.Type == (int)SDLEventType.Quit ||
				    (sdlEvent.Type == (int)SDLEventType.WindowCloseRequested &&
				     sdlEvent.Window.WindowID == SDL.GetWindowID(rawWindow)))
				{
					done = true;
				}
			}
			
			// Minimized Check
			if ((SDL.GetWindowFlags(rawWindow) & SDLWindowFlags.Minimized) != 0)
			{
				SDL.Delay(10);
				continue;
			}
			
			// New Frame
			ImGuiImplSDL3.SDLGPU3NewFrame();
			ImGuiImplSDL3.NewFrame();
			ImGui.NewFrame();
			
			// Your Stuff
			
			// Enough of your Stuff ;)
			
			// Rendering
			ImGui.Render();
			ImDrawData* drawData = ImGui.GetDrawData();
			
			bool isMinimized = 
				drawData->DisplaySize.X <= 0 || 
				drawData->DisplaySize.Y <= 0;
			
			var cmdBuffer = SDL.AcquireGPUCommandBuffer(rawDevice);
			SDLGPUTexture* swapTex;
			SDL.AcquireGPUSwapchainTexture(cmdBuffer, rawWindow, &swapTex,
				null, null);

			if (swapTex != null && isMinimized)
			{
				ImGuiImplSDL3.SDLGPU3PrepareDrawData(drawData, 
					(SDLGPUCommandBuffer*)cmdBuffer);

				var targetInfo = new SDLGPUColorTargetInfo
				{
					Texture = swapTex,
					ClearColor = new SDLFColor(clearColor.X, clearColor.Y,
						clearColor.Z, clearColor.W),
					LoadOp = SDLGPULoadOp.Clear,
					StoreOp = SDLGPUStoreOp.Store,
					MipLevel = 0,
					LayerOrDepthPlane = 0
				};

				SDLGPURenderPass* renderPass = SDL.BeginGPURenderPass(cmdBuffer,
					&targetInfo, 1, null);
				
				ImGuiImplSDL3.SDLGPU3RenderDrawData(drawData,
					(SDLGPUCommandBuffer*)cmdBuffer,
					(Hexa.NET.ImGui.Backends.SDL3.SDLGPURenderPass*)renderPass,
					null);
				
				SDL.EndGPUComputePass((SDLGPUComputePass*)renderPass);
			}
			
			// Viewports (multiple windows)
			if ((io.ConfigFlags & ImGuiConfigFlags.ViewportsEnable) != 0)
			{
				ImGui.UpdatePlatformWindows();
				ImGui.RenderPlatformWindowsDefault();
			}

			SDL.SubmitGPUCommandBuffer(cmdBuffer);
		}
		
		// Cleanup
		SDL.WaitForGPUIdle(rawDevice);
		
		ImGuiImplSDL3.Shutdown();
		ImGuiImplSDL3.SDLGPU3Shutdown();
		
		SDL.ReleaseWindowFromGPUDevice(rawDevice, rawWindow);
		SDL.DestroyGPUDevice(rawDevice);
		SDL.DestroyWindow(rawWindow);
		SDL.Quit();
	}
}

