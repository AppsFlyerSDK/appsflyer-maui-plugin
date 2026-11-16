package com.appsflyer.maui;

import com.appsflyer.pluginbridge.model.RpcResponse;

import org.json.JSONArray;
import org.json.JSONObject;
import org.junit.Test;

import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.Iterator;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

public class RpcEnvelopeTest {

    // Gradle runs unit tests from the module dir (native/android/shim).
    private static final String FIXTURE = "../../../tests/contract/android-sdk-error.json";

    @Test
    public void successEnvelopeCarriesData() throws Exception {
        Map<String, Object> payload = new HashMap<>();
        payload.put("uid", "abc123");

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
        Map<String, Object> map = new TreeMap<>();
        for (Iterator<String> keys = json.keys(); keys.hasNext(); ) {
            String key = keys.next();
            map.put(key, canonicalValue(json.get(key)));
        }
        return map;
    }

    private static Object canonicalValue(Object value) throws Exception {
        if (value instanceof JSONObject) {
            return canonical((JSONObject) value);
        }
        if (value instanceof JSONArray) {
            JSONArray array = (JSONArray) value;
            List<Object> list = new ArrayList<>(array.length());
            for (int i = 0; i < array.length(); i++) {
                list.add(canonicalValue(array.get(i)));
            }
            return list;
        }
        return value;
    }
}
