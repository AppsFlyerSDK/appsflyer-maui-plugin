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

    public interface EventListener {
        void onEvent(String eventJson);
    }

    public interface ContextProvider {
        Context getContext();
    }

    private final Object lock = new Object();
    private ContextProvider contextProvider;
    private volatile EventListener eventListener;
    private AppsFlyerRpcHandler handler;

    public void setContextProvider(ContextProvider provider) {
        synchronized (lock) {
            this.contextProvider = provider;
            // Drop cached handler so ensureHandler re-snapshots the new provider.
            this.handler = null;
        }
    }

    public void setEventListener(EventListener listener) {
        this.eventListener = listener;
    }

    public String executeJson(String request) {
        try {
            AppsFlyerRpcHandler rpc = ensureHandler();
            if (rpc == null) {
                return RpcEnvelope.protocolError(
                        RpcErrorCodes.SDK_NOT_INITIALIZED,
                        "ContextProvider is not set");
            }
            RpcResponse response = rpc.execute(request != null ? request : "");
            return RpcEnvelope.from(response);
        } catch (Exception e) {
            return RpcEnvelope.protocolError(
                    RpcErrorCodes.INTERNAL_ERROR,
                    e.getMessage() != null ? e.getMessage() : "Unexpected native RPC failure");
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
            ContextProvider provider = contextProvider;
            Function0<Context> contextFn = () -> {
                Context ctx = provider.getContext();
                if (ctx == null) {
                    throw new IllegalStateException("ContextProvider returned null Context");
                }
                return ctx;
            };
            Function1<String, Unit> notifier = eventJson -> {
                EventListener current = eventListener;
                if (current != null) {
                    current.onEvent(eventJson);
                }
                return Unit.INSTANCE;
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
