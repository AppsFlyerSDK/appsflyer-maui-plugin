package com.appsflyer.maui;

import com.appsflyer.pluginbridge.model.RpcResponse;

import org.json.JSONObject;
import org.junit.Test;

import java.util.HashMap;
import java.util.Map;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

public class RpcEnvelopeTest {

    @Test
    public void successEnvelopeCarriesIdAndData() throws Exception {
        Map<String, Object> payload = new HashMap<>();
        payload.put("uid", "abc123");

        JSONObject envelope = new JSONObject(RpcEnvelope.from("maui-17", new RpcResponse.Success<>(payload)));

        assertEquals("maui-17", envelope.getString("id"));
        assertFalse(envelope.has("error"));
        JSONObject result = envelope.getJSONObject("result");
        assertTrue(result.getBoolean("success"));
        assertEquals("abc123", result.getJSONObject("data").getString("uid"));
    }

    @Test
    public void protocolErrorUsesTopLevelError() throws Exception {
        JSONObject envelope = new JSONObject(
                RpcEnvelope.from("maui-18", new RpcResponse.Error(422, "Missing parameter eventName")));

        assertEquals("maui-18", envelope.getString("id"));
        assertFalse(envelope.has("result"));
        JSONObject error = envelope.getJSONObject("error");
        assertEquals(422, error.getInt("code"));
        assertEquals("Missing parameter eventName", error.getString("message"));
    }

    @Test
    public void sdkErrorUsesResultSuccessFalse() throws Exception {
        // Non-protocol code → SDK failure inside result (iOS parity for handler-level errors).
        JSONObject envelope = new JSONObject(
                RpcEnvelope.from("maui-19", new RpcResponse.Error(40, "start completed with error")));

        assertEquals("maui-19", envelope.getString("id"));
        assertFalse(envelope.has("error"));
        JSONObject result = envelope.getJSONObject("result");
        assertFalse(result.getBoolean("success"));
        assertEquals(40, result.getInt("errorCode"));
        assertEquals("sdk_error", result.getString("errorType"));
        assertEquals("start completed with error", result.getString("message"));
    }

    @Test
    public void voidSuccessPutsNullData() throws Exception {
        JSONObject envelope = new JSONObject(RpcEnvelope.from("maui-20", RpcResponse.VoidSuccess.INSTANCE));
        assertTrue(envelope.getJSONObject("result").getBoolean("success"));
        assertTrue(envelope.getJSONObject("result").isNull("data"));
    }
}
