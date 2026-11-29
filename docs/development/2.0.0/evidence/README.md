# Benchmark evidence catalog and repository audit

The language and storage audit reviewed 2,655 tracked paths from the development baseline, 151 repository pull requests, and 411 issues. It translated authored planning documents and reports, including the 1.12.0 scope notes, and the four historical 2.0.0 PR descriptions that used Polish. Localized resources, multilingual fixtures, source snapshots, and raw results remain byte-for-byte intact.

The six integrated ZIP archives accounted for 6,856,204 bytes in the previous current tree. Each archive passed a ZIP integrity check, matched its recorded SHA-256, and has a verified copy in the project owner’s durable out-of-repository storage. The links below identify the same bytes in already published Git history. Download the original archive and verify the checksum before using it in a release comparison.

| Archive in Git history | Bytes | SHA-256 |
| --- | ---: | --- |
| [performance-baseline-windows-5ee4218.zip](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-baseline-windows-5ee4218.zip) | 66,107 | `ac8b46f1800787a7b775dd4e4db8b45f153fdeabf43dab6a66257daf18ed1a9b` |
| [performance-s02-c1-3x.zip](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c1-3x.zip) | 430,105 | `9ed013b2942eb0df612a35a181262f071f85a7b53427768abe0a95612daf4b3b` |
| [performance-s02-c-4x.zip](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c-4x.zip) | 1,125,750 | `edb44d59ee31b453c45d99cb0ee130b09a3239ef0443e33a55b2608e370e00f4` |
| [performance-s02-c-final.zip](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c-final.zip) | 993,136 | `b9d75dbba7e55aff86411c3f2480ef5238ae958fdd14848919ab9ac82c7841fc` |
| [performance-s02-c-targeted.zip](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-c-targeted.zip) | 3,614,659 | `4a9eedcf3371cc8ce53f42db65208badc5a41cfa1a4904345701b6e771c46d81` |
| [performance-s02-d-frame-pacing.zip](https://github.com/ProGraMajster/ModernFormsNext/blob/e2f3040d7c626e6afb6988624fd255c6a80b467e/docs/development/2.0.0/evidence/performance-s02-d-frame-pacing.zip) | 626,447 | `b09466e6d7131b4960bef510ae53bf0fff38d65fbcc38f11d1de50a842e374ec` |

The 1.12.1 baseline identity and intermediate 2.0.0 measurements remain in the [benchmark policy](../PERFORMANCE-BENCHMARKS.md) and [machine-readable registry](../performance-benchmarks.json). The required PR job checks changed documentation paths for generated archives and diagnostics before classifying the diff. Continue to use [the repository evidence policy](../../../../AGENTS.md#generated-artifacts-and-evidence-policy) for new measurements.
