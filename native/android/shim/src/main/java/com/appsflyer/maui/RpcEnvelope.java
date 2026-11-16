package com.appsflyer.maui;

import com.appsflyer.pluginbridge.model.RpcErrorCodes;
import com.appsflyer.pluginbridge.model.RpcResponse;

import org.json.JSONException;
import org.json.JSONObject;

/**
 * Builds the iOS-shaped JSON-RPC envelope {@code {result}} or {@code {error}} from Kotlin
 * {@link RpcResponse}.
 */
final class RpcEnvelope {

    private RpcEnvelope() {}

    static String from(RpcResponse response) {
        if (response instanceof RpcResponse.Success) {
            Object data = ((RpcResponse.Success<?>) response).getResult();
            return success(data);
        }
        if (response instanceof RpcResponse.VoidSuccess) {
            return success(JSONObject.NULL);
        }
        if (response instanceof RpcResponse.Error) {
            RpcResponse.Error error = (RpcResponse.Error) response;
            int code = error.getCode();
            if (code == RpcErrorCodes.BAD_REQUEST
                    || code == RpcErrorCodes.METHOD_NOT_FOUND
                    || code == RpcErrorCodes.INVALID_PARAMETERS
                    || code == RpcErrorCodes.INTERNAL_ERROR
                    || code == RpcErrorCodes.SDK_NOT_INITIALIZED) {
                return protocolError(code, error.getMessage());
            }
            return sdkError(code, error.getMessage());
        }
        return protocolError(RpcErrorCodes.INTERNAL_ERROR, "Unknown RpcResponse type");
    }

    static String success(Object data) {
        try {
            JSONObject result = new JSONObject();
            result.put("success", true);
            result.put("data", wrapData(data));
            JSONObject envelope = new JSONObject();
            envelope.put("result", result);
            return envelope.toString();
        } catch (JSONException e) {
            return protocolError(RpcErrorCodes.INTERNAL_ERROR, "Failed to encode success envelope");
        }
    }

    static String protocolError(int code, String message) {
        try {
            JSONObject error = new JSONObject();
            error.put("code", code);
            error.put("message", message != null ? message : "");
            JSONObject envelope = new JSONObject();
            envelope.put("error", error);
            return envelope.toString();
        } catch (JSONException e) {
            return "{\"error\":{\"code\":500,\"message\":\"Failed to encode protocol error\"}}";
        }
    }

    static String sdkError(int code, String message) {
        try {
            JSONObject result = new JSONObject();
            result.put("success", false);
            if (message != null && !message.isEmpty()) {
                result.put("message", message);
                result.put("error", message);
            }
            result.put("errorType", "sdk_error");
            result.put("errorCode", code);
            JSONObject envelope = new JSONObject();
            envelope.put("result", result);
            return envelope.toString();
        } catch (JSONException e) {
            return protocolError(RpcErrorCodes.INTERNAL_ERROR, "Failed to encode SDK error envelope");
        }
    }

    private static Object wrapData(Object data) {
        if (data == null || data == JSONObject.NULL) {
            return JSONObject.NULL;
        }
        Object wrapped = JSONObject.wrap(data);
        return wrapped != null ? wrapped : data.toString();
    }
}
