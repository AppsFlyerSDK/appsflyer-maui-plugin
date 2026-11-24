package com.appsflyer.maui;

import com.appsflyer.pluginbridge.model.RpcErrorCodes;
import com.appsflyer.pluginbridge.model.RpcResponse;

import org.json.JSONArray;
import org.json.JSONObject;
import org.junit.Test;

import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.HashMap;
import java.util.Iterator;
import java.util.List;
import java.util.Map;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

public class RpcEnvelopeTest {

    // Gradle runs unit tests from the module dir (native/android/shim).
    private static final String FIXTURE = "../../../tests/contract/android-sdk-error.json";

    @Test
    public void successEnvelopeCarriesData() throws Exception {
        Map<String, Object> payload = Map.of("uid", "abc123");

        JSONObject envelope = new JSONObject(RpcEnvelope.from(new RpcResponse.Success<>(payload)));

        assertFalse(envelope.has("error"));
        JSONObject result = envelope.getJSONObject("result");
        assertTrue(result.getBoolean("success"));
        assertEquals("abc123", result.getJSONObject("data").getString("uid"));
    }

    @Test
    public void protocolErrorUsesTopLevelError() throws Exception {
        JSONObject envelope = new JSONObject(
                RpcEnvelope.from(new RpcResponse.Error(422, "Missing parameter eventName")));

        assertFalse(envelope.has("result"));
        JSONObject error = envelope.getJSONObject("error");
        assertEquals(422, error.getInt("code"));
        assertEquals("Missing parameter eventName", error.getString("message"));
    }

    @Test
    public void everyProtocolErrorCodeUsesTopLevelError() throws Exception {
        int[] codes = {
                RpcErrorCodes.BAD_REQUEST,
                RpcErrorCodes.METHOD_NOT_FOUND,
                RpcErrorCodes.INVALID_PARAMETERS,
                RpcErrorCodes.INTERNAL_ERROR,
                RpcErrorCodes.SDK_NOT_INITIALIZED,
        };
        for (int code : codes) {
            JSONObject envelope = new JSONObject(RpcEnvelope.from(new RpcResponse.Error(code, "boom " + code)));

            assertFalse("code " + code, envelope.has("result"));
            JSONObject error = envelope.getJSONObject("error");
            assertEquals(code, error.getInt("code"));
            assertEquals("boom " + code, error.getString("message"));
        }
    }

    @Test
    public void successEnvelopeWrapsList() throws Exception {
        JSONObject envelope = new JSONObject(RpcEnvelope.from(new RpcResponse.Success<>(List.of("a", 2))));

        JSONArray data = envelope.getJSONObject("result").getJSONArray("data");
        assertEquals(2, data.length());
        assertEquals("a", data.getString(0));
        assertEquals(2, data.getInt(1));
    }

    @Test
    public void successEnvelopeWrapsNestedMap() throws Exception {
        Map<String, Object> payload = Map.of("outer", Map.of("inner", List.of(1, 2)));

        JSONObject envelope = new JSONObject(RpcEnvelope.from(new RpcResponse.Success<>(payload)));

        JSONObject data = envelope.getJSONObject("result").getJSONObject("data");
        assertEquals(2, data.getJSONObject("outer").getJSONArray("inner").length());
        assertEquals(2, data.getJSONObject("outer").getJSONArray("inner").getInt(1));
    }

    @Test
    public void sdkErrorEnvelopeMatchesSharedFixture() throws Exception {
        String expected = new String(Files.readAllBytes(Paths.get(FIXTURE)), StandardCharsets.UTF_8).trim();

        assertJsonEqual(expected, RpcEnvelope.from(new RpcResponse.Error(40, "start completed with error")));
        assertJsonEqual(expected, RpcEnvelope.sdkError(40, "start completed with error"));
    }

    @Test
    public void sdkErrorOmitsNullOrEmptyMessage() throws Exception {
        String expected = "{\"result\":{\"success\":false,\"errorType\":\"sdk_error\",\"errorCode\":40}}";
        assertJsonEqual(expected, RpcEnvelope.sdkError(40, null));
        assertJsonEqual(expected, RpcEnvelope.sdkError(40, ""));
    }

    @Test
    public void voidSuccessPutsNullData() throws Exception {
        JSONObject envelope = new JSONObject(RpcEnvelope.from(RpcResponse.VoidSuccess.INSTANCE));
        assertTrue(envelope.getJSONObject("result").getBoolean("success"));
        assertTrue(envelope.getJSONObject("result").isNull("data"));
    }

    private static void assertJsonEqual(String expected, String actual) throws Exception {
        assertEquals("envelope differs from fixture\nexpected: " + expected + "\nactual:   " + actual,
                canonical(new JSONObject(expected)), canonical(new JSONObject(actual)));
    }

    // android.jar's org.json (first on the compile classpath) has no JSONObject.similar.
    private static Map<String, Object> canonical(JSONObject json) throws Exception {
        Map<String, Object> map = new HashMap<>();
        for (Iterator<String> keys = json.keys(); keys.hasNext(); ) {
            String key = keys.next();
            Object value = json.get(key);
            map.put(key, value instanceof JSONObject nested ? canonical(nested) : value);
        }
        return map;
    }
}
