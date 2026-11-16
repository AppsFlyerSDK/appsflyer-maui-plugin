package com.appsflyer.maui;

import android.content.Context;
import android.content.ContextWrapper;

import com.appsflyer.pluginbridge.model.RpcErrorCodes;

import org.json.JSONObject;
import org.junit.Test;

import java.util.ArrayList;
import java.util.List;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;
import static org.junit.Assert.fail;

public class AppsFlyerMauiShimTest {

    private static final String SDK_VERSION_REQUEST = "{\"id\":\"maui-5\",\"method\":\"getSdkVersion\",\"params\":{}}";
    private static final String UID_REQUEST = "{\"id\":\"maui-6\",\"method\":\"getAppsFlyerUID\",\"params\":{}}";

    private static final class RecordingCallback implements AppsFlyerMauiShim.JsonCallback {
        final List<String> results = new ArrayList<>();

        @Override
        public void onResult(String jsonEnvelope) {
            results.add(jsonEnvelope);
        }

        JSONObject single() throws Exception {
            assertEquals("callback must be invoked exactly once", 1, results.size());
            return new JSONObject(results.get(0));
        }
    }

    private static AppsFlyerMauiShim.ContextProvider throwingProvider(final String message) {
        return new AppsFlyerMauiShim.ContextProvider() {
            @Override
            public Context getContext() {
                throw new RuntimeException(message);
            }
        };
    }

    private static JSONObject execute(AppsFlyerMauiShim shim, String request) throws Exception {
        RecordingCallback callback = new RecordingCallback();
        shim.executeJson(request, callback);
        return callback.single();
    }

    @Test
    public void missingContextProviderReturnsSdkNotInitialized() throws Exception {
        JSONObject envelope = execute(new AppsFlyerMauiShim(), SDK_VERSION_REQUEST);

        assertFalse(envelope.has("result"));
        JSONObject error = envelope.getJSONObject("error");
        assertEquals("expected SDK_NOT_INITIALIZED (503)", RpcErrorCodes.SDK_NOT_INITIALIZED, error.getInt("code"));
        assertEquals("ContextProvider is not set", error.getString("message"));
    }

    @Test
    public void contextProviderFailureReturnsInternalError() throws Exception {
        AppsFlyerMauiShim shim = new AppsFlyerMauiShim();
        shim.setContextProvider(throwingProvider("boom"));

        JSONObject envelope = execute(shim, UID_REQUEST);

        JSONObject error = envelope.getJSONObject("error");
        assertEquals("expected INTERNAL_ERROR (500)", RpcErrorCodes.INTERNAL_ERROR, error.getInt("code"));
        assertEquals("boom", error.getString("message"));
    }

    @Test
    public void setContextProviderInvalidatesCachedHandlerAndRejectsNullContext() throws Exception {
        AppsFlyerMauiShim shim = new AppsFlyerMauiShim();
        shim.setContextProvider(new AppsFlyerMauiShim.ContextProvider() {
            @Override
            public Context getContext() {
                return new ContextWrapper(null);
            }
        });
        assertEquals(
                RpcErrorCodes.INVALID_PARAMETERS,
                execute(shim, "{not json").getJSONObject("error").getInt("code"));

        shim.setContextProvider(throwingProvider("swapped"));
        JSONObject swapped = execute(shim, UID_REQUEST).getJSONObject("error");
        assertEquals(RpcErrorCodes.INTERNAL_ERROR, swapped.getInt("code"));
        assertEquals("swapped", swapped.getString("message"));

        shim.setContextProvider(new AppsFlyerMauiShim.ContextProvider() {
            @Override
            public Context getContext() {
                return null;
            }
        });
        JSONObject nullCtx = execute(shim, UID_REQUEST).getJSONObject("error");
        assertEquals(RpcErrorCodes.INTERNAL_ERROR, nullCtx.getInt("code"));
        assertEquals("ContextProvider returned null Context", nullCtx.getString("message"));

        shim.setContextProvider(null);
        JSONObject cleared = execute(shim, SDK_VERSION_REQUEST).getJSONObject("error");
        assertEquals(RpcErrorCodes.SDK_NOT_INITIALIZED, cleared.getInt("code"));
        assertEquals("ContextProvider is not set", cleared.getString("message"));
    }

    @Test
    public void nullCallbackThrowsBeforeInvokingContextProvider() {
        final boolean[] invoked = {false};
        AppsFlyerMauiShim shim = new AppsFlyerMauiShim();
        shim.setContextProvider(new AppsFlyerMauiShim.ContextProvider() {
            @Override
            public Context getContext() {
                invoked[0] = true;
                return new ContextWrapper(null);
            }
        });

        try {
            shim.executeJson(UID_REQUEST, null);
            fail("expected NullPointerException for null callback");
        } catch (NullPointerException e) {
            assertEquals("callback", e.getMessage());
        }

        assertFalse("ContextProvider must not be invoked when callback is null", invoked[0]);
    }

    @Test
    public void throwingCallbackIsInvokedOnceAndExceptionPropagates() {
        final List<String> results = new ArrayList<>();
        AppsFlyerMauiShim.JsonCallback callback = new AppsFlyerMauiShim.JsonCallback() {
            @Override
            public void onResult(String jsonEnvelope) {
                results.add(jsonEnvelope);
                throw new IllegalStateException("callback failed");
            }
        };

        try {
            new AppsFlyerMauiShim().executeJson(SDK_VERSION_REQUEST, callback);
            fail("expected the callback's exception to propagate");
        } catch (IllegalStateException e) {
            assertEquals("callback failed", e.getMessage());
        }

        assertEquals("callback must not be re-invoked after it throws", 1, results.size());
    }

    @Test
    public void malformedOrNullRequestReturnsProtocolError() throws Exception {
        AppsFlyerMauiShim shim = new AppsFlyerMauiShim();
        shim.setContextProvider(new AppsFlyerMauiShim.ContextProvider() {
            @Override
            public Context getContext() {
                return new ContextWrapper(null);
            }
        });

        for (String request : new String[] {"{not json", null}) {
            JSONObject envelope = execute(shim, request);

            assertFalse(envelope.has("result"));
            JSONObject error = envelope.getJSONObject("error");
            assertEquals(
                    "expected INVALID_PARAMETERS (422) for request=" + request,
                    RpcErrorCodes.INVALID_PARAMETERS,
                    error.getInt("code"));
            assertTrue(
                    "message should name the JSON parse failure for request=" + request
                            + ", got: " + error.getString("message"),
                    error.getString("message").startsWith("Invalid JSON format"));
        }
    }
}
