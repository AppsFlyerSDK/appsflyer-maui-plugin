package com.appsflyer.maui;

import android.content.Context;

import com.appsflyer.AppsFlyerLib;
import com.appsflyer.pluginbridge.handler.AppsFlyerRpcHandler;
import com.appsflyer.pluginbridge.model.RpcErrorCodes;
import com.appsflyer.pluginbridge.model.RpcResponse;
import com.appsflyer.pluginbridge.parser.JsonRpcRequestParser;

import kotlin.Unit;
import kotlin.jvm.functions.Function0;
import kotlin.jvm.functions.Function1;

/**
 * Thin Java facade over {@link AppsFlyerRpcHandler} for .NET MAUI bindings.
 * C# owns threading; this class stays synchronous on the caller thread.
 */
public final class AppsFlyerMauiShim {

    public interface JsonCallback {
        void onResult(String jsonEnvelope);
    }

    public interface EventListener {
        void onEvent(String eventJson);
    }

    public interface ContextProvider {
        Context getContext();
    }

    private final Object lock = new Object();
    private ContextProvider contextProvider;
    private EventListener eventListener;
    private AppsFlyerRpcHandler handler;

    public void setContextProvider(ContextProvider provider) {
        synchronized (lock) {
            this.contextProvider = provider;
            this.handler = null; // al: rebuild on next execute; fine until multi-provider hot-swap
        }
    }

    public void setEventListener(EventListener listener) {
        synchronized (lock) {
            this.eventListener = listener;
            this.handler = null;
        }
    }

    public void executeJson(String request, JsonCallback callback) {
        if (callback == null) {
            return;
        }
        String requestId = RpcEnvelope.extractRequestId(request);
        try {
            AppsFlyerRpcHandler rpc = ensureHandler();
            if (rpc == null) {
                callback.onResult(RpcEnvelope.protocolError(
                        requestId,
                        RpcErrorCodes.SDK_NOT_INITIALIZED,
                        "ContextProvider is not set"));
                return;
            }
            RpcResponse response = rpc.execute(request != null ? request : "");
            callback.onResult(RpcEnvelope.from(requestId, response));
        } catch (Exception e) {
            callback.onResult(RpcEnvelope.protocolError(
                    requestId,
                    RpcErrorCodes.INTERNAL_ERROR,
                    e.getMessage() != null ? e.getMessage() : "Unexpected native RPC failure"));
        }
    }

    private AppsFlyerRpcHandler ensureHandler() {
        synchronized (lock) {
            if (handler != null) {
                return handler;
            }
            if (contextProvider == null) {
                return null;
            }
            final ContextProvider provider = contextProvider;
            final EventListener listener = eventListener;
            Function0<Context> contextFn = new Function0<Context>() {
                @Override
                public Context invoke() {
                    return provider.getContext();
                }
            };
            Function1<String, Unit> notifier = new Function1<String, Unit>() {
                @Override
                public Unit invoke(String eventJson) {
                    EventListener current = listener;
                    if (current != null) {
                        current.onEvent(eventJson);
                    }
                    return Unit.INSTANCE;
                }
            };
            // Java sees the full primary ctor (no @JvmOverloads on the bridge).
            handler = new AppsFlyerRpcHandler(
                    contextFn,
                    notifier,
                    AppsFlyerLib.getInstance(),
                    new JsonRpcRequestParser());
            return handler;
        }
    }
}
