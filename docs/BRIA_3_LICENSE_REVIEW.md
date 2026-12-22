# BRIA RMBG 3.0 — integration and licence review

Reviewed on 22 December 2026 against FrameShift 1.25.1 (`40865ec`) and BRIA's public terms.

## Model terms

BRIA publishes RMBG 3.0 and Fibo 2.0 Edit Turbo public weights under CC BY-NC 4.0. Commercial use requires a separate agreement with BRIA. The official repositories require authentication and acceptance of their access conditions. The user must retain the notices and comply with the applicable terms for every locally installed component.

- [RMBG 3.0 model card](https://huggingface.co/briaai/RMBG-3.0) and [licence file](https://huggingface.co/briaai/RMBG-3.0/blob/main/LICENSE).
- [Fibo 2.0 Edit Turbo model card](https://huggingface.co/briaai/Fibo-2.0-edit-turbo) and [commercial licensing](https://platform.bria.ai/licensing/pricing?model=fibo-2-turbo).
- [CC BY-NC 4.0 legal text](https://creativecommons.org/licenses/by-nc/4.0/legalcode.en), especially sections 2 and 3.
- The public Hugging Face model API metadata for [RMBG 3.0](https://huggingface.co/api/models/briaai/RMBG-3.0) and [Fibo 2.0 Edit Turbo](https://huggingface.co/api/models/briaai/Fibo-2.0-edit-turbo) also confirms that access requires a declaration of intended use, acknowledgement of separate commercial licensing and acceptance of BRIA's privacy policy and terms. Academic access is limited to non-commercial research and teaching and is subject to request.
- [BRIA legal terms and policies](https://bria.ai/legal-lobby) and [self-hosted commercial deployment guidance](https://docs.bria.ai/self-hosted/overview). Commercial agreements may impose additional obligations, such as an attribution agent. The existing offline adapter is not qualified for these contracts.

## Verified integration

| Check | Evidence |
| --- | --- |
| Weights separate from product distribution | The model catalog marks `bria-3` as manual-only with an empty download URL. Git tracks the adapter and instructions, with no BRIA weights. The local 1.25.1 publish directory contains only `INSTALL.txt` and `remove_background.py` under `Workers/Bria3`. |
| Optional Explorer entry | `installer/FrameShift.iss` defines the component as custom and identifies manual installation; `MenuCommands.cs` passes `--rmbg-model bria-3`. |
| Official access route | The setup guide instructs the user to accept both official gated repositories, authenticate via the Hugging Face CLI, and download locally. The app does not fetch these repositories itself. |
| Offline inference | `BriaDiffusionEngine.cs` launches the user-installed Python environment. The adapter loads local safetensors using `local_files_only=True` and `trust_remote_code=False`. |
| User-facing notice | Localized setup text specifies CC BY-NC 4.0, manual installation and non-commercial use. Documentation now explicitly explains separate commercial licensing. |
| GPL scope | FrameShift distributes its own code under GPLv3. The user obtains the separately licensed weights directly from BRIA; they remain under their own terms. |

## Assessment and limits

The reviewed public terms and source/distribution design show no identified licence violation in FrameShift's distribution of its own adapter. The GNU GPL applies to FrameShift code, while the independent model weights carry BRIA's restrictions. The application cannot determine whether a user's planned use is commercial. The user must secure BRIA's permission for commercial use of these models, and may choose an appropriately licensed alternative such as BiRefNet.

This technical review is based on the published model cards, RMBG licence file, public access-form metadata, BRIA legal guidance and local source/publish evidence. The authenticated checkout and separately gated Fibo licence file were unavailable for independent inspection. No legal opinion or written approval from BRIA is established. The review did not execute the gated download, sign access terms, or independently unpack the installer binary. The existing preflight checks file presence rather than pinned hashes for these manual weights.

Maintain the current distribution boundary and attribute BRIA in all documentation about this option. Do not copy model weights, downloaded upstream assets or the user's environment into the FrameShift release payload. Recheck the upstream terms before changing the integration or any redistribution policy.

See [third-party notices](../THIRD_PARTY_NOTICES.md) and [manual setup](../src/FrameShift/Workers/Bria3/INSTALL.txt).
