using System;
using Foundation;
using ObjCRuntime;

namespace AppsFlyer.Maui.Bindings.iOS
{
	// Aligned with AppsFlyerRPC-Swift.h from AppsFlyerRPC.xcframework (static zip):
	//   @interface AppsFlyerRPCBridge : NSObject
	//   + (AppsFlyerRPCBridge *)shared;
	//   - (void)executeJson:(NSString *)jsonRequest completion:(void (^)(NSString *))completion;
	//   - (void)setEventHandler:(void (^)(NSString *))handler;
	//   - (void)removeEventHandler;
	// Re-verify against headers under native/ios/frameworks/ when bumping RPC versions.

	// Swift @objc class; runtime name is the mangled _TtC... (see AppsFlyerRPC-Swift.h SWIFT_CLASS).
	// Use Action<string> + BlockCallback so bgen emits valid block trampolines.
	[BaseType(typeof(NSObject), Name = "_TtC12AppsFlyerRPC18AppsFlyerRPCBridge")]
	[DisableDefaultCtor]
	interface AppsFlyerRPCBridge
	{
		[Static]
		[Export("shared")]
		AppsFlyerRPCBridge Shared { get; }

		[Export("executeJson:completion:")]
		void ExecuteJson(string jsonRequest, [BlockCallback] Action<string> completion);

		[Export("setEventHandler:")]
		void SetEventHandler([BlockCallback] Action<string> handler);

		[Export("removeEventHandler")]
		void RemoveEventHandler();
	}
}
