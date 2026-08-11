document.addEventListener("DOMContentLoaded", () => {
    const fileInput = document.getElementById("pdfFile");
    const fileName = document.getElementById("fileName");
    const fileSize = document.getElementById("fileSize");
    const clearFile = document.getElementById("clearFile");
    const dropZone = document.getElementById("dropZone");
    const uploadForm = document.getElementById("uploadForm");
    const analyzeButton = document.getElementById("analyzeButton");
    const buttonText = document.getElementById("buttonText");
    const buttonLoading = document.getElementById("buttonLoading");
    const maxFileSize = 10 * 1024 * 1024;

    if (!fileInput || !uploadForm || !analyzeButton) {
        return;
    }

    const formatSize = (size) => `${(size / (1024 * 1024)).toFixed(2)} MB`;

    const showFile = (file) => {
        const valid = file
            && file.size > 0
            && file.size <= maxFileSize
            && (file.type === "application/pdf" || file.name.toLowerCase().endsWith(".pdf"));

        if (!valid) {
            fileInput.value = "";
            fileName.textContent = file && file.size > maxFileSize
                ? "Ukuran file maksimal 10 MB"
                : "File yang diperbolehkan hanya PDF";
            fileSize.textContent = "";
            analyzeButton.disabled = true;
            clearFile.hidden = true;
            return;
        }

        const transfer = new DataTransfer();
        transfer.items.add(file);
        fileInput.files = transfer.files;
        fileName.textContent = file.name;
        fileSize.textContent = formatSize(file.size);
        analyzeButton.disabled = false;
        clearFile.hidden = false;
    };

    fileInput.addEventListener("change", () => showFile(fileInput.files[0]));

    ["dragenter", "dragover"].forEach((eventName) => {
        dropZone?.addEventListener(eventName, (event) => {
            event.preventDefault();
            dropZone.classList.add("is-dragging");
        });
    });

    ["dragleave", "drop"].forEach((eventName) => {
        dropZone?.addEventListener(eventName, (event) => {
            event.preventDefault();
            dropZone.classList.remove("is-dragging");
        });
    });

    dropZone?.addEventListener("drop", (event) => showFile(event.dataTransfer.files[0]));

    clearFile?.addEventListener("click", () => {
        fileInput.value = "";
        fileName.textContent = "Belum ada file dipilih";
        fileSize.textContent = "";
        analyzeButton.disabled = true;
        clearFile.hidden = true;
    });

    uploadForm.addEventListener("submit", (event) => {
        if (!fileInput.files.length || analyzeButton.disabled) {
            event.preventDefault();
            return;
        }

        buttonText.hidden = true;
        buttonLoading.style.display = "inline-flex";
        analyzeButton.disabled = true;
    });
});
