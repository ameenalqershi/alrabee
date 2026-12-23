package com.alrabee.alrabee_candidate

import android.app.Activity
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.Color
import android.graphics.pdf.PdfRenderer
import android.os.ParcelFileDescriptor
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel
import java.io.ByteArrayOutputStream
import java.io.File
import kotlin.math.min

class MainActivity : FlutterActivity() {
    private val role = "candidate"
    private val requestCode = 7131
    private var pending: MethodChannel.Result? = null
    private var payload: ByteArray? = null
    private var rendering = false
    private fun pdf(bytes: ByteArray) = bytes.size in 5..5242880 &&
        bytes.copyOfRange(0, 5).contentEquals("%PDF-".toByteArray(Charsets.US_ASCII))
    private fun reject(result: MethodChannel.Result) = result.error("document_error", "Document unavailable", null)
    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        cacheDir.listFiles()?.filter { it.name.startsWith("alrabee-pdf-") && it.name.endsWith(".pdf") }?.forEach { it.delete() }
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, "com.alrabee/documents").setMethodCallHandler { call, result ->
            val bytes = call.argument<ByteArray>("bytes")
            when (call.method) {
                "renderPdf" -> {
                    val page = call.argument<Int>("page")
                    if (role == "employer" || bytes == null || !pdf(bytes) || page == null || page < 0 || rendering) {
                        reject(result)
                    } else {
                        rendering = true
                        Thread {
                            var tmp: File? = null
                            try {
                                val file = File.createTempFile("alrabee-pdf-", ".pdf", cacheDir)
                                tmp = file
                                file.writeBytes(bytes)
                                val rendered = ParcelFileDescriptor.open(file, ParcelFileDescriptor.MODE_READ_ONLY).use { fd ->
                                    // PdfRenderer owns the descriptor; dup prevents double ownership.
                                    file.delete()
                                    PdfRenderer(ParcelFileDescriptor.dup(fd.fileDescriptor)).use { renderer ->
                                        require(page < renderer.pageCount)
                                        renderer.openPage(page).use { source ->
                                            require(source.width > 0 && source.height > 0)
                                            val scale = min(1200.0 / source.width, 1800.0 / source.height)
                                            val bitmap = Bitmap.createBitmap((source.width * scale).toInt().coerceAtLeast(1), (source.height * scale).toInt().coerceAtLeast(1), Bitmap.Config.ARGB_8888)
                                            try {
                                                bitmap.eraseColor(Color.WHITE)
                                                source.render(bitmap, null, null, PdfRenderer.Page.RENDER_MODE_FOR_DISPLAY)
                                                val out = ByteArrayOutputStream()
                                                check(bitmap.compress(Bitmap.CompressFormat.PNG, 100, out))
                                                mapOf("count" to renderer.pageCount, "image" to out.toByteArray())
                                            } finally { bitmap.recycle() }
                                        }
                                    }
                                }
                                runOnUiThread { rendering = false; result.success(rendered) }
                            } catch (_: Exception) {
                                runOnUiThread { rendering = false; reject(result) }
                            } finally { tmp?.delete(); bytes.fill(0) }
                        }.start()
                    }
                }
                "save" -> {
                    val kind = call.argument<String>("kind")
                    val valid = bytes != null && when (kind) {
                        "pdf" -> role == "candidate" && pdf(bytes)
                        "json" -> role != "admin" && bytes.size in 1..10485760
                        else -> false
                    }
                    if (!valid || pending != null) {
                        reject(result)
                    } else {
                        pending = result
                        payload = bytes
                        val intent = Intent(Intent.ACTION_CREATE_DOCUMENT).apply {
                            addCategory(Intent.CATEGORY_OPENABLE)
                            type = if (kind == "pdf") "application/pdf" else "application/json"
                            putExtra(Intent.EXTRA_TITLE, if (kind == "pdf") "alrabee-cv.pdf" else "alrabee-personal-data.json")
                        }
                        try { startActivityForResult(intent, requestCode) }
                        catch (_: Exception) { finishSave(false, true) }
                    }
                }
                else -> result.notImplemented()
            }
        }
    }
    private fun finishSave(saved: Boolean, failed: Boolean = false) {
        val result = pending
        pending = null
        payload?.fill(0)
        payload = null
        if (result != null) {
            if (failed) reject(result) else result.success(saved)
        }
    }
    @Deprecated("Used for system document picker result")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode != this.requestCode || pending == null) return
        if (resultCode != Activity.RESULT_OK) { finishSave(false); return }
        val uri = data?.data
        val bytes = payload
        if (uri == null || uri.scheme != "content" || bytes == null) { finishSave(false, true); return }
        try {
            contentResolver.openOutputStream(uri, "w")?.use { it.write(bytes) } ?: error("No output stream")
            finishSave(true)
        } catch (_: Exception) { finishSave(false, true) }
    }
    override fun onDestroy() {
        if (pending != null) finishSave(false)
        super.onDestroy()
    }
}
