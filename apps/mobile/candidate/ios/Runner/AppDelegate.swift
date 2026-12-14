import Flutter
import UIKit
import PDFKit

@main
@objc class AppDelegate: FlutterAppDelegate, FlutterImplicitEngineDelegate, UIDocumentPickerDelegate {
  private let role = "candidate"
  private var pending: FlutterResult?
  private var exportDirectory: URL?
  private var rendering = false

  override func application(
    _ application: UIApplication,
    didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]?
  ) -> Bool {
    return super.application(application, didFinishLaunchingWithOptions: launchOptions)
  }

  func didInitializeImplicitFlutterEngine(_ engineBridge: FlutterImplicitEngineBridge) {
    GeneratedPluginRegistrant.register(with: engineBridge.pluginRegistry)
    guard let registrar = engineBridge.pluginRegistry.registrar(forPlugin: "AlrabeeDocuments") else { return }
    let channel = FlutterMethodChannel(name: "com.alrabee/documents", binaryMessenger: registrar.messenger())
    channel.setMethodCallHandler { [weak self] call, result in
      guard let self = self else {
        result(FlutterError(code: "document_error", message: "Document unavailable", details: nil))
        return
      }
      self.handleDocument(call, result)
    }
    let fm = FileManager.default
    if let children = try? fm.contentsOfDirectory(at: fm.temporaryDirectory, includingPropertiesForKeys: nil) {
      for url in children where url.lastPathComponent.hasPrefix("alrabee-export-") {
        try? fm.removeItem(at: url)
      }
    }
  }

  private func failure(_ result: FlutterResult) {
    result(FlutterError(code: "document_error", message: "Document unavailable", details: nil))
  }

  private func validPdf(_ data: Data) -> Bool {
    return data.count >= 5 && data.count <= 5 * 1024 * 1024 &&
      data.prefix(5).elementsEqual(Data("%PDF-".utf8))
  }

  private func handleDocument(_ call: FlutterMethodCall, _ result: @escaping FlutterResult) {
    guard call.method == "save" || call.method == "renderPdf" else { result(FlutterMethodNotImplemented); return }
    guard let args = call.arguments as? [String: Any],
          let raw = args["bytes"] as? FlutterStandardTypedData else { failure(result); return }
    let data = raw.data
    if call.method == "renderPdf" {
      guard role != "employer", validPdf(data), !rendering,
            let index = args["page"] as? Int, index >= 0 else { failure(result); return }
      rendering = true
      DispatchQueue.global(qos: .userInitiated).async { [weak self] in
        autoreleasepool {
          let document = PDFDocument(data: data)
          var output: [String: Any]?
          if let doc = document, index < doc.pageCount, let page = doc.page(at: index) {
            let box = page.bounds(for: .mediaBox)
            if box.width.isFinite && box.height.isFinite && box.width > 0 && box.height > 0 {
              let scale = min(1200 / box.width, 1800 / box.height)
              let size = CGSize(width: max(1, box.width * scale), height: max(1, box.height * scale))
              if let image = page.thumbnail(of: size, for: .mediaBox).pngData() {
                output = ["count": doc.pageCount, "image": FlutterStandardTypedData(bytes: image)]
              }
            }
          }
          DispatchQueue.main.async {
            self?.rendering = false
            if let output = output { result(output) }
            else { result(FlutterError(code: "document_error", message: "Document unavailable", details: nil)) }
          }
        }
      }
      return
    }

    guard pending == nil, let kind = args["kind"] as? String,
          (kind == "pdf" && role == "candidate" && validPdf(data)) ||
          (kind == "json" && role != "admin" && !data.isEmpty && data.count <= 10 * 1024 * 1024)
    else { failure(result); return }
    guard let window = UIApplication.shared.connectedScenes
      .compactMap({ $0 as? UIWindowScene })
      .flatMap({ $0.windows })
      .first(where: { $0.isKeyWindow }),
      var presenter = window.rootViewController else { failure(result); return }
    while let next = presenter.presentedViewController { presenter = next }
    let fm = FileManager.default
    let dir = fm.temporaryDirectory.appendingPathComponent("alrabee-export-" + UUID().uuidString, isDirectory: true)
    let url = dir.appendingPathComponent(kind == "pdf" ? "alrabee-cv.pdf" : "alrabee-personal-data.json")
    do {
      try fm.createDirectory(at: dir, withIntermediateDirectories: false)
      try data.write(to: url, options: [.atomic, .completeFileProtection])
      var excluded = url
      var values = URLResourceValues()
      values.isExcludedFromBackup = true
      try excluded.setResourceValues(values)
      let picker: UIDocumentPickerViewController
      if #available(iOS 14.0, *) {
        picker = UIDocumentPickerViewController(forExporting: [url], asCopy: true)
      } else {
        picker = UIDocumentPickerViewController(url: url, in: .exportToService)
      }
      pending = result
      exportDirectory = dir
      picker.delegate = self
      picker.modalPresentationStyle = .fullScreen
      presenter.present(picker, animated: true)
    } catch {
      try? fm.removeItem(at: dir)
      failure(result)
    }
  }

  private func finishExport(_ saved: Bool) {
    if let url = exportDirectory { try? FileManager.default.removeItem(at: url) }
    exportDirectory = nil
    let result = pending
    pending = nil
    result?(saved)
  }

  func documentPicker(_ controller: UIDocumentPickerViewController, didPickDocumentsAt urls: [URL]) {
    finishExport(!urls.isEmpty)
  }

  func documentPickerWasCancelled(_ controller: UIDocumentPickerViewController) {
    finishExport(false)
  }
}
