package com.appsflyer.maui;

import android.content.ContextWrapper;

import com.appsflyer.pluginbridge.model.RpcErrorCodes;

import org.json.JSONObject;
import org.junit.Test;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

public class AppsFlyerMauiShimTest {

    private static final String SDK_VERSION_REQUEST = "{\"id\":\"maui-5\",\"method\":\"getSdkVersion\",\"params\":{}}";
    private static final String UID_REQUEST = "{\"id\":\"maui-6\",\"method\":\"getAppsFlyerUID\",\"params\":{}}";

    private static AppsFlyerMauiShim.ContextProvider throwingProvider(String message) {
        return () -> {
            throw new RuntimeException(message);
        };
    }

    private static JSONObject execute(AppsFlyerMauiShim shim, String request) throws Exception {
        return new JSONObject(shim.executeJson(request));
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
        shim.setContextProvider(() -> new ContextWrapper(null));
        assertEquals(
                RpcErrorCodes.INVALID_PARAMETERS,
                execute(shim, "{not json").getJSONObject("error").getInt("code"));

        shim.setContextProvider(throwingProvider("swapped"));
        JSONObject swapped = execute(shim, UID_REQUEST).getJSONObject("error");
        assertEquals(RpcErrorCodes.INTERNAL_ERROR, swapped.getInt("code"));
        assertEquals("swapped", swapped.getString("message"));

        shim.setContextProvider(() -> null);
        JSONObject nullCtx = execute(shim, UID_REQUEST).getJSONObject("error");
        assertEquals(RpcErrorCodes.INTERNAL_ERROR, nullCtx.getInt("code"));
        assertEquals("ContextProvider returned null Context", nullCtx.getString("message"));

        shim.setContextProvider(null);
        JSONObject cleared = execute(shim, SDK_VERSION_REQUEST).getJSONObject("error");
        assertEquals(RpcErrorCodes.SDK_NOT_INITIALIZED, cleared.getInt("code"));
        assertEquals("ContextProvider is not set", cleared.getString("message"));
    }

    @Test
    public void malformedOrNullRequestReturnsProtocolError() throws Exception {
        AppsFlyerMauiShim shim = new AppsFlyerMauiShim();
        shim.setContextProvider(() -> new ContextWrapper(null));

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
