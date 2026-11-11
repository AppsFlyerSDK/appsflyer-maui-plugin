package com.appsflyer.maui;

import com.appsflyer.pluginbridge.model.RpcErrorCodes;
import com.appsflyer.pluginbridge.model.RpcResponse;

import org.json.JSONException;
import org.json.JSONObject;

/**
 * Builds the iOS-shaped JSON-RPC envelope {@code {id, result, error}} from Kotlin
 * {@link RpcResponse}. Android's parser ignores request {@code id}; this class carries it.
 */
public final class RpcEnvelope {

    private RpcEnvelope() {}

    /**
     * Protocol / transport error codes from {@link RpcErrorCodes}.
     * Any other {@link RpcResponse.Error} code is treated as an SDK failure inside {@code result}.
     */
    static boolean isProtocolCode(int code) {
        return code == RpcErrorCodes.BAD_REQUEST
                || code == RpcErrorCodes.METHOD_NOT_FOUND
                || code == RpcErrorCodes.INVALID_PARAMETERS
                || code == RpcErrorCodes.INTERNAL_ERROR
                || code == RpcErrorCodes.SDK_NOT_INITIALIZED;
    }

    public static String from(String requestId, RpcResponse response) {
        if (response instanceof RpcResponse.Success) {
            Object data = ((RpcResponse.Success<?>) response).getResult();
            return success(requestId, data);
        }
        if (response instanceof RpcResponse.VoidSuccess) {
            return success(requestId, JSONObject.NULL);
        }
        if (response instanceof RpcResponse.Error) {
            RpcResponse.Error error = (RpcResponse.Error) response;
            if (isProtocolCode(error.getCode())) {
                return protocolError(requestId, error.getCode(), error.getMessage());
            }
            return sdkError(requestId, error.getCode(), error.getMessage());
        }
        return protocolError(requestId, RpcErrorCodes.INTERNAL_ERROR, "Unknown RpcResponse type");
    }

    public static String success(String requestId, Object data) {
        try {
            JSONObject result = new JSONObject();
            result.put("success", true);
            result.put("data", wrapData(data));
            JSONObject envelope = new JSONObject();
            putId(envelope, requestId);
            envelope.put("result", result);
            return envelope.toString();
        } catch (JSONException e) {
            return protocolError(requestId, RpcErrorCodes.INTERNAL_ERROR, "Failed to encode success envelope");
        }
    }

    public static String protocolError(String requestId, int code, String message) {
        try {
            JSONObject error = new JSONObject();
            error.put("code", code);
            error.put("message", message != null ? message : "");
            JSONObject envelope = new JSONObject();
            putId(envelope, requestId);
            envelope.put("error", error);
            return envelope.toString();
        } catch (JSONException e) {
            return "{\"error\":{\"code\":500,\"message\":\"Failed to encode protocol error\"}}";
        }
    }

    public static String sdkError(String requestId, int code, String message) {
        try {
            JSONObject result = new JSONObject();
            result.put("success", false);
            result.put("message", message != null ? message : "");
            result.put("error", message != null ? message : "");
            result.put("errorType", "sdk_error");
            result.put("errorCode", code);
            JSONObject envelope = new JSONObject();
            putId(envelope, requestId);
            envelope.put("result", result);
            return envelope.toString();
        } catch (JSONException e) {
            return protocolError(requestId, RpcErrorCodes.INTERNAL_ERROR, "Failed to encode SDK error envelope");
        }
    }

    static String extractRequestId(String requestJson) {
        if (requestJson == null || requestJson.isEmpty()) {
            return null;
        }
        try {
            String id = new JSONObject(requestJson).optString("id", null);
            return (id == null || id.isEmpty()) ? null : id;
        } catch (JSONException e) {
            return null;
        }
    }

    private static void putId(JSONObject envelope, String requestId) throws JSONException {
        if (requestId != null && !requestId.isEmpty()) {
            envelope.put("id", requestId);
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
