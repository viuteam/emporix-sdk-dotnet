# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

Versions come from Git tags, derived by MinVer. From 0.2.0 onwards the tag is cut
by Release Please when its release pull request is merged, and the sections below
it are generated from the commit history — see
[docs/releasing.md](docs/releasing.md).

## [0.33.2](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.33.1...v0.33.2) (2026-12-29)


### Fixed

* send Content-Language when storing custom instances in bulk ([#198](https://github.com/viuteam/emporix-sdk-dotnet/issues/198)) ([aa3b4a1](https://github.com/viuteam/emporix-sdk-dotnet/commit/aa3b4a1f340ce2b7eded48a2a40ecd4418a49983))

## [0.33.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.33.0...v0.33.1) (2026-12-29)


### Documentation

* document the token exchange 502 and the employee restriction on agent chat ([#191](https://github.com/viuteam/emporix-sdk-dotnet/issues/191)) ([71a57f0](https://github.com/viuteam/emporix-sdk-dotnet/commit/71a57f0e1dd32c3dce83f5b9d880b8f6c21a880b))

## [0.33.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.32.0...v0.33.0) (2026-12-29)


### Added

* read enum lists in generated mixins and refuse incomplete values on request ([#194](https://github.com/viuteam/emporix-sdk-dotnet/issues/194)) ([0567db0](https://github.com/viuteam/emporix-sdk-dotnet/commit/0567db0bae77e61f876c8334f6035f7afbf700d7))

## [0.32.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.31.2...v0.32.0) (2026-12-29)


### Added

* search custom instances by page, with sort and total ([#192](https://github.com/viuteam/emporix-sdk-dotnet/issues/192)) ([ce42f2a](https://github.com/viuteam/emporix-sdk-dotnet/commit/ce42f2a89b441d72e791cc393e07b71b22c0ca12))

## [0.31.2](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.31.1...v0.31.2) (2026-12-28)


### Fixed

* ask for every language when reading custom instances ([#189](https://github.com/viuteam/emporix-sdk-dotnet/issues/189)) ([0ab65f4](https://github.com/viuteam/emporix-sdk-dotnet/commit/0ab65f43504cee2c55875827bdd85037b4d90b9b))

## [0.31.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.31.0...v0.31.1) (2026-12-28)


### Fixed

* send Content-Language with custom instances and AI agents ([#187](https://github.com/viuteam/emporix-sdk-dotnet/issues/187)) ([e0b4a33](https://github.com/viuteam/emporix-sdk-dotnet/commit/e0b4a332a15406beba218c489f1edb4f938c1683))

## [0.31.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.30.0...v0.31.0) (2026-12-23)


### ⚠ BREAKING CHANGES

* sync Emporix specifications, reshape product sale-price mixin and AI file-tool types ([#183](https://github.com/viuteam/emporix-sdk-dotnet/issues/183))

### Added

* sync Emporix specifications, reshape product sale-price mixin and AI file-tool types ([#183](https://github.com/viuteam/emporix-sdk-dotnet/issues/183)) ([d10b206](https://github.com/viuteam/emporix-sdk-dotnet/commit/d10b206c8fc4965da6a7efc42731fb5c1678c690))

## [0.30.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.29.0...v0.30.0) (2026-12-22)


### ⚠ BREAKING CHANGES

* **mixins:** SchemaType is no longer an enum. SchemaResponse.Types and SchemaTypes hold strings, for example "PRODUCT" instead of SchemaType.PRODUCT.
* sync Emporix specifications and keep quote history values as raw JSON ([#179](https://github.com/viuteam/emporix-sdk-dotnet/issues/179))

### Added

* sync Emporix specifications and keep quote history values as raw JSON ([#179](https://github.com/viuteam/emporix-sdk-dotnet/issues/179)) ([b080fee](https://github.com/viuteam/emporix-sdk-dotnet/commit/b080fee28092347f0f7156af5f1e57bfa6815364))


### Fixed

* **mixins:** read tenants with custom entity types, filter pull, keep undeclared attributes ([#182](https://github.com/viuteam/emporix-sdk-dotnet/issues/182)) ([3b30587](https://github.com/viuteam/emporix-sdk-dotnet/commit/3b30587ac458fa26862f96c81b8e2fb75cdf9c3a))


### Dependencies

* bump YamlDotNet to 18.1.2 for GHSA-r5w3-c3gf-w53h ([#181](https://github.com/viuteam/emporix-sdk-dotnet/issues/181)) ([eab4a9e](https://github.com/viuteam/emporix-sdk-dotnet/commit/eab4a9ec7c458bbda46635966e2f48a09b2e97c6))

## [0.29.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.28.1...v0.29.0) (2026-12-18)


### ⚠ BREAKING CHANGES

* **price:** PriceService.SearchAsync takes a PriceModels.SearchPrices and returns IReadOnlyList of PriceModels.ItemPricesResponse instead of a query string with paging and a page of GetPrice. PriceService.MatchAsync takes a PriceModels.Match instead of a PriceModels.SearchPrices.

### Fixed

* **price:** search prices by item ids and match with the match body ([#176](https://github.com/viuteam/emporix-sdk-dotnet/issues/176)) ([8415db5](https://github.com/viuteam/emporix-sdk-dotnet/commit/8415db5c30312b8da5d874274b77142e0f6127cb))


### Documentation

* **ai:** document agent routing and reserved agent ids ([#175](https://github.com/viuteam/emporix-sdk-dotnet/issues/175)) ([d402a65](https://github.com/viuteam/emporix-sdk-dotnet/commit/d402a6561de75904cd9ab9d43f3cbcdd0624e64b))

## [0.28.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.28.0...v0.28.1) (2026-12-18)


### Fixed

* **customer:** renew a session with GET and the refresh token in the query ([#172](https://github.com/viuteam/emporix-sdk-dotnet/issues/172)) ([2abb475](https://github.com/viuteam/emporix-sdk-dotnet/commit/2abb47593414a350c2c6bed7be6e8b64e46935a5))


### Dependencies

* Bump the development group with 4 updates ([#170](https://github.com/viuteam/emporix-sdk-dotnet/issues/170)) ([2e5bdc4](https://github.com/viuteam/emporix-sdk-dotnet/commit/2e5bdc4b3de1efcf7dc421c28ba3b70fbd099c4b))

## [0.28.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.27.1...v0.28.0) (2026-12-18)


### Added

* **customer:** start a separate anonymous session per call with Customers.StartAnonymousSessionAsync ([288e766](https://github.com/viuteam/emporix-sdk-dotnet/commit/288e766aec48eee9f531fa6951823d492adbae7d))


### Fixed

* **customer:** send the token to invalidate as accessToken on logout ([288e766](https://github.com/viuteam/emporix-sdk-dotnet/commit/288e766aec48eee9f531fa6951823d492adbae7d))
* **deps:** require Microsoft.Extensions 10.0, not 11.0, on net10.0 ([288e766](https://github.com/viuteam/emporix-sdk-dotnet/commit/288e766aec48eee9f531fa6951823d492adbae7d))

## [0.27.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.27.0...v0.27.1) (2026-12-17)


### Fixed

* generate localized mixin attributes as text, run emporix-mixins generate again ([#166](https://github.com/viuteam/emporix-sdk-dotnet/issues/166)) ([cbdb920](https://github.com/viuteam/emporix-sdk-dotnet/commit/cbdb9209208268c09c9af85dfe65a1fcdab28bc2))


### Documentation

* explain who may continue an AI agent session ([#165](https://github.com/viuteam/emporix-sdk-dotnet/issues/165)) ([2d284b1](https://github.com/viuteam/emporix-sdk-dotnet/commit/2d284b1006389f2117be4735662979af40bc496c))

## [0.27.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.26.3...v0.27.0) (2026-12-17)


### Added

* let emporix-mixins reach a tenant on another host ([#161](https://github.com/viuteam/emporix-sdk-dotnet/issues/161)) ([0f31434](https://github.com/viuteam/emporix-sdk-dotnet/commit/0f3143422c96fc4b61b8d867e731aa7f1ce413bc))


### Fixed

* list every generated property in the mixin attribute table ([#162](https://github.com/viuteam/emporix-sdk-dotnet/issues/162)) ([930c171](https://github.com/viuteam/emporix-sdk-dotnet/commit/930c1718b6c6ce91ab0d8ac5baf01dffd0a3ca70))

## [0.26.3](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.26.2...v0.26.3) (2026-12-15)


### Documentation

* document read-only mixins and restricted price fields from the spec sync ([#159](https://github.com/viuteam/emporix-sdk-dotnet/issues/159)) ([7fa167e](https://github.com/viuteam/emporix-sdk-dotnet/commit/7fa167e901b3c6e82c6a8b8b69eec015effb31e3))

## [0.26.2](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.26.1...v0.26.2) (2026-12-15)


### Documentation

* describe the monthly import limit and the switched-off import tool ([#155](https://github.com/viuteam/emporix-sdk-dotnet/issues/155)) ([16192a2](https://github.com/viuteam/emporix-sdk-dotnet/commit/16192a2fbd1d2d42af5d53bfc0740c4e08ca15fa))

## [0.26.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.26.0...v0.26.1) (2026-12-10)


### Fixed

* write mixins from a JsonElement or a JsonObject in every service ([#152](https://github.com/viuteam/emporix-sdk-dotnet/issues/152)) ([b4e927c](https://github.com/viuteam/emporix-sdk-dotnet/commit/b4e927c0660af60a12fb822a8f979976004dbd29))

## [0.26.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.25.0...v0.26.0) (2026-12-10)


### ⚠ BREAKING CHANGES

* sync Emporix specifications and build the discriminated AI and webhook schemas as plain typed objects ([#150](https://github.com/viuteam/emporix-sdk-dotnet/issues/150))

### Added

* sync Emporix specifications and build the discriminated AI and webhook schemas as plain typed objects ([#150](https://github.com/viuteam/emporix-sdk-dotnet/issues/150)) ([f955dff](https://github.com/viuteam/emporix-sdk-dotnet/commit/f955dffa51c615c8cbc68842e908550d7c7a555e))

## [0.25.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.24.0...v0.25.0) (2026-12-09)


### ⚠ BREAKING CHANGES

* SignUpAsync takes CustomerSignup. RequestPasswordResetAsync, ResendActivationAsync and ExchangeTokenAsync gain an optional parameter before auth, so code compiled against the old signatures must be rebuilt, and a call that passes auth without its name no longer compiles. CurrentCartQuery.SiteCode is no longer required and is nullable.

### Added

* reach site-scoped customer accounts from the customer and cart facades ([#147](https://github.com/viuteam/emporix-sdk-dotnet/issues/147)) ([372745a](https://github.com/viuteam/emporix-sdk-dotnet/commit/372745adee9f127055f2730567520c0d8b861012))

## [0.24.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.23.0...v0.24.0) (2026-12-08)


### ⚠ BREAKING CHANGES

* sync Emporix specifications with segment item exclusion, typed approval operations and the renamed price search element ([#144](https://github.com/viuteam/emporix-sdk-dotnet/issues/144))

### Added

* sync Emporix specifications with segment item exclusion, typed approval operations and the renamed price search element ([#144](https://github.com/viuteam/emporix-sdk-dotnet/issues/144)) ([7e33466](https://github.com/viuteam/emporix-sdk-dotnet/commit/7e334660a21aa3c949cea1d740c5fa549ee55ba5))

## [0.23.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.22.0...v0.23.0) (2026-12-05)


### ⚠ BREAKING CHANGES

* CategoryAssignmentOperations.CreateManyAsync and BulkUpsertByReferenceAsync return IReadOnlyList of CategoryModels.BulkAssignmentResponseItem instead of BulkAssignmentResult. Code naming BulkAssignment, BulkAssignmentUpsert, BulkAssignmentResult, Ref4 or Ref4Type in CategoryModels has to use the new names.

### Added

* send a quote to its customer and follow the renamed category assignment types ([#141](https://github.com/viuteam/emporix-sdk-dotnet/issues/141)) ([8d73ab3](https://github.com/viuteam/emporix-sdk-dotnet/commit/8d73ab3392fa6615af8d4d52bfa80ced53ce9ee6))


### Fixed

* sync generated types with upstream Emporix specifications ([#140](https://github.com/viuteam/emporix-sdk-dotnet/issues/140)) ([bbb5a06](https://github.com/viuteam/emporix-sdk-dotnet/commit/bbb5a06aa58c52c62ba11611994d67e8e618aa71))

## [0.22.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.21.0...v0.22.0) (2026-12-04)


### ⚠ BREAKING CHANGES

* IndexingService.ReindexAsync and RagIndexerService.ReindexAsync are removed. Start a reindex job with IndexingService.StartReindexJobAsync instead.

### Added

* drop the two reindex calls Emporix removed upstream ([#138](https://github.com/viuteam/emporix-sdk-dotnet/issues/138)) ([e9010de](https://github.com/viuteam/emporix-sdk-dotnet/commit/e9010de663041e3fc4f2c2592315ec7b9982468e))


### Fixed

* sync generated types with upstream Emporix specifications ([#137](https://github.com/viuteam/emporix-sdk-dotnet/issues/137)) ([35d6193](https://github.com/viuteam/emporix-sdk-dotnet/commit/35d6193706947eb57ffd72f759fbf3d8e309d762))

## [0.21.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.20.2...v0.21.0) (2026-12-02)


### ⚠ BREAKING CHANGES

* drop the removed availability location types and empty the known gaps ([#134](https://github.com/viuteam/emporix-sdk-dotnet/issues/134))

### Added

* drop the removed availability location types and empty the known gaps ([#134](https://github.com/viuteam/emporix-sdk-dotnet/issues/134)) ([bfb273e](https://github.com/viuteam/emporix-sdk-dotnet/commit/bfb273e0360cc6362f9544cb82c3f4472a3abe24))


### Fixed

* sync generated types with upstream Emporix specifications ([#133](https://github.com/viuteam/emporix-sdk-dotnet/issues/133)) ([c6480af](https://github.com/viuteam/emporix-sdk-dotnet/commit/c6480afbbbebb2b1a06cc7cb9aded5e622ade12f))

## [0.20.2](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.20.1...v0.20.2) (2026-12-01)


### Dependencies

* Bump coverlet.collector and 5 others ([#132](https://github.com/viuteam/emporix-sdk-dotnet/issues/132)) ([7444e45](https://github.com/viuteam/emporix-sdk-dotnet/commit/7444e454bb9087ff57fb490912b218d5ddbaade9))
* Bump Microsoft.Extensions.Configuration and 2 others ([#130](https://github.com/viuteam/emporix-sdk-dotnet/issues/130)) ([9893a8d](https://github.com/viuteam/emporix-sdk-dotnet/commit/9893a8d2cf0baa7fe4b8810905edbf5c2d9475bb))
* Bump Microsoft.Extensions.Logging.Abstractions from 10.0.14 to 11.0.0 ([#128](https://github.com/viuteam/emporix-sdk-dotnet/issues/128)) ([89c6682](https://github.com/viuteam/emporix-sdk-dotnet/commit/89c6682aa5c6c6c6b78612393311240e70acc171))
* Bump the development group with 7 updates ([#127](https://github.com/viuteam/emporix-sdk-dotnet/issues/127)) ([86dbf66](https://github.com/viuteam/emporix-sdk-dotnet/commit/86dbf66831d74becd524f2f69e51bfa43f5b0a0d))

## [0.20.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.20.0...v0.20.1) (2026-11-24)


### Fixed

* document the 7-day audit log window and vendor cursor paging ([#124](https://github.com/viuteam/emporix-sdk-dotnet/issues/124)) ([541f80e](https://github.com/viuteam/emporix-sdk-dotnet/commit/541f80e59f9b597b0e188e54ee5f1850774eb888))

## [0.20.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.19.0...v0.20.0) (2026-11-24)


### ⚠ BREAKING CHANGES

* ListAllAsync, SearchByQueryAsync, GetManyByIdAsync, ListSubcategoriesAsync, ListParentsAsync, GetTreeAsync and RebuildTreeAsync on CategoryService, and ListAsync, ListAssignedIdsAsync and ListCategoriesByReferenceAsync on CategoryAssignmentOperations gain an optional showUnpublished parameter before auth. RebuildTreeAsync returns Task of CategoryTree instead of Task. Code compiled against the old signatures must be rebuilt, and a call that passes auth without its name no longer compiles.
* CategoryService.GetAsync gains an optional showUnpublished parameter before auth. Code compiled against the old signature must be rebuilt, and a call that passes auth without its name no longer compiles.
* CategoryService.CreateAsync, ReplaceAsync and UpdateAsync gain an optional publish parameter before auth. Code compiled against the old signatures must be rebuilt, and a call that passes auth without its name no longer compiles.

### Added

* bulk and partial updates for availability, categories, media and products ([#118](https://github.com/viuteam/emporix-sdk-dotnet/issues/118)) ([aeacbde](https://github.com/viuteam/emporix-sdk-dotnet/commit/aeacbde13ea64ab6189866fc2253fbe6311e2d6e))


### Fixed

* read unpublished categories by id ([#121](https://github.com/viuteam/emporix-sdk-dotnet/issues/121)) ([11b28d1](https://github.com/viuteam/emporix-sdk-dotnet/commit/11b28d17c3d9c2dbc007163304251f1156ff921d))
* send showUnpublished on every category read that declares it ([#122](https://github.com/viuteam/emporix-sdk-dotnet/issues/122)) ([924c509](https://github.com/viuteam/emporix-sdk-dotnet/commit/924c509204db8297b30ef29441a849df59f69300))
* send the publish flag on single category writes ([#119](https://github.com/viuteam/emporix-sdk-dotnet/issues/119)) ([2ad99e6](https://github.com/viuteam/emporix-sdk-dotnet/commit/2ad99e64cb1cacf95f487e16f646b86d92cdce8a))

## [0.19.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.18.1...v0.19.0) (2026-11-21)


### Added

* manage failed webhook messages and their restart jobs ([#116](https://github.com/viuteam/emporix-sdk-dotnet/issues/116)) ([f9c2424](https://github.com/viuteam/emporix-sdk-dotnet/commit/f9c24241e521471ac3dcf29a2cfd2a00a3fe4a99))

## [0.18.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.18.0...v0.18.1) (2026-11-16)


### Fixed

* let emporix-mixins run where only a newer .NET runtime is installed ([#113](https://github.com/viuteam/emporix-sdk-dotnet/issues/113)) ([ca08d53](https://github.com/viuteam/emporix-sdk-dotnet/commit/ca08d53aebec3f7668371662d56aae31d261b8c2))
* sync generated types with upstream Emporix specifications ([#109](https://github.com/viuteam/emporix-sdk-dotnet/issues/109)) ([5f449c1](https://github.com/viuteam/emporix-sdk-dotnet/commit/5f449c1f61becfde99c282cae24eabfc49180efe))
* sync generated types with upstream Emporix specifications ([#111](https://github.com/viuteam/emporix-sdk-dotnet/issues/111)) ([0909d17](https://github.com/viuteam/emporix-sdk-dotnet/commit/0909d1728f8347433bfe44ada729121c595cdc24))
* sync generated types with upstream Emporix specifications ([#114](https://github.com/viuteam/emporix-sdk-dotnet/issues/114)) ([01e0c1b](https://github.com/viuteam/emporix-sdk-dotnet/commit/01e0c1b086d2755f1f08169085c52308be811bfe))

## [0.18.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.17.0...v0.18.0) (2026-11-10)


### Added

* delete an IAM group with its members, and keep the schema ArrayType name through the sync ([#107](https://github.com/viuteam/emporix-sdk-dotnet/issues/107)) ([e949977](https://github.com/viuteam/emporix-sdk-dotnet/commit/e949977e53b82c23262cb93228a4cc08f392c9ea))


### Fixed

* sync generated types with upstream Emporix specifications ([#106](https://github.com/viuteam/emporix-sdk-dotnet/issues/106)) ([551a22b](https://github.com/viuteam/emporix-sdk-dotnet/commit/551a22b3b187f1febb4fd7c30fbfef101d59ac06))

## [0.17.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.16.1...v0.17.0) (2026-11-07)


### Added

* queue a failed import file again ([#105](https://github.com/viuteam/emporix-sdk-dotnet/issues/105)) ([752462a](https://github.com/viuteam/emporix-sdk-dotnet/commit/752462aa2b3df1101b1b38add69fb0ccae94ea07))


### Fixed

* sync generated types with upstream Emporix specifications ([#103](https://github.com/viuteam/emporix-sdk-dotnet/issues/103)) ([80f2729](https://github.com/viuteam/emporix-sdk-dotnet/commit/80f27292eece4a3f25a9d509f0216caa21aecef7))

## [0.16.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.16.0...v0.16.1) (2026-11-05)


### Fixed

* sync generated types with upstream Emporix specifications ([#101](https://github.com/viuteam/emporix-sdk-dotnet/issues/101)) ([2add852](https://github.com/viuteam/emporix-sdk-dotnet/commit/2add85225ece95856f4ffa2e7388c63489ef1745))

## [0.16.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.15.1...v0.16.0) (2026-11-03)


### ⚠ BREAKING CHANGES

* drop the IAM roles, permissions and resources Emporix removed ([#99](https://github.com/viuteam/emporix-sdk-dotnet/issues/99))

### Added

* drop the IAM roles, permissions and resources Emporix removed ([#99](https://github.com/viuteam/emporix-sdk-dotnet/issues/99)) ([d8596be](https://github.com/viuteam/emporix-sdk-dotnet/commit/d8596be23c11080308c80ccf9060119989624492))

## [0.15.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.15.0...v0.15.1) (2026-11-02)


### Dependencies

* Bump Microsoft.Extensions.Logging.Abstractions from 10.0.12 to 10.0.14 ([#96](https://github.com/viuteam/emporix-sdk-dotnet/issues/96)) ([ff7bf63](https://github.com/viuteam/emporix-sdk-dotnet/commit/ff7bf63969efbb065664239e507190f68c37ee27))
* Bump Microsoft.Extensions.Options from 10.0.12 to 10.0.14 ([#97](https://github.com/viuteam/emporix-sdk-dotnet/issues/97)) ([b91913f](https://github.com/viuteam/emporix-sdk-dotnet/commit/b91913f0ee321e313e27bc70865b55bd0171ecc5))
* Bump the development group with 4 updates ([#95](https://github.com/viuteam/emporix-sdk-dotnet/issues/95)) ([3fc425e](https://github.com/viuteam/emporix-sdk-dotnet/commit/3fc425ef8050b6ad97a189cb536abdbba6feb967))

## [0.15.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.14.0...v0.15.0) (2026-10-30)


### Added

* write search native tools, and name the kind of every tool written ([#93](https://github.com/viuteam/emporix-sdk-dotnet/issues/93)) ([faf5cf6](https://github.com/viuteam/emporix-sdk-dotnet/commit/faf5cf65dee64b19e3d398b8cedaf3110b04087d))

## [0.14.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.13.0...v0.14.0) (2026-10-28)


### Added

* manage the file queue of a file-based import stream ([#91](https://github.com/viuteam/emporix-sdk-dotnet/issues/91)) ([45da865](https://github.com/viuteam/emporix-sdk-dotnet/commit/45da8656a3de9c58c9e2e5bb389e43e000a1f585))

## [0.13.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.12.5...v0.13.0) (2026-10-27)


### ⚠ BREAKING CHANGES

* ListTreesAsync and SearchTreesAsync gain optional parameters before auth. Code compiled against the old signatures must be rebuilt, and a call that passes auth without its name no longer compiles.

### Added

* filter category trees by type, category and publication ([#89](https://github.com/viuteam/emporix-sdk-dotnet/issues/89)) ([208539c](https://github.com/viuteam/emporix-sdk-dotnet/commit/208539cf35f66ae4b9cf220067a8fa99fad9c1b4))

## [0.12.5](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.12.4...v0.12.5) (2026-10-27)


### Fixed

* sync generated types with upstream Emporix specifications ([#87](https://github.com/viuteam/emporix-sdk-dotnet/issues/87)) ([ed97374](https://github.com/viuteam/emporix-sdk-dotnet/commit/ed97374ecd75fb1748ca2261d0927d1ce85189e0))

## [0.12.4](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.12.3...v0.12.4) (2026-10-22)


### Fixed

* sync generated types with upstream Emporix specifications ([#85](https://github.com/viuteam/emporix-sdk-dotnet/issues/85)) ([43f3e10](https://github.com/viuteam/emporix-sdk-dotnet/commit/43f3e105677209e16ad112a6b8817825ff0d7d04))

## [0.12.3](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.12.2...v0.12.3) (2026-10-20)


### Fixed

* sync generated types with upstream Emporix specifications ([#83](https://github.com/viuteam/emporix-sdk-dotnet/issues/83)) ([599ed5e](https://github.com/viuteam/emporix-sdk-dotnet/commit/599ed5edcccc704c32019bbb2934c00bc8bcf3bc))

## [0.12.2](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.12.1...v0.12.2) (2026-10-19)


### Fixed

* sync generated types with upstream Emporix specifications ([#81](https://github.com/viuteam/emporix-sdk-dotnet/issues/81)) ([15beb9f](https://github.com/viuteam/emporix-sdk-dotnet/commit/15beb9f8ad739bc00a7febf99655c9d67f668169))

## [0.12.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.12.0...v0.12.1) (2026-10-14)


### Fixed

* sync generated types with upstream Emporix specifications ([#79](https://github.com/viuteam/emporix-sdk-dotnet/issues/79)) ([94a5db8](https://github.com/viuteam/emporix-sdk-dotnet/commit/94a5db80c6298056a7113f927962460eeac69d87))

## [0.12.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.11.2...v0.12.0) (2026-10-14)


### ⚠ BREAKING CHANGES

* CancelRunAsync gains an optional force parameter before auth, so code compiled against the old signature must be rebuilt.

### Fixed

* queued import runs, and cancelling a resumable one ([#77](https://github.com/viuteam/emporix-sdk-dotnet/issues/77)) ([7a87a54](https://github.com/viuteam/emporix-sdk-dotnet/commit/7a87a5495ed9df33bcaf943fa25d0a0e93efa98a))

## [0.11.2](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.11.1...v0.11.2) (2026-10-12)


### Fixed

* sync generated types with upstream Emporix specifications ([#74](https://github.com/viuteam/emporix-sdk-dotnet/issues/74)) ([6296e9a](https://github.com/viuteam/emporix-sdk-dotnet/commit/6296e9acc1f7374afeed7404abe70832f7514437))
* sync generated types with upstream Emporix specifications ([#76](https://github.com/viuteam/emporix-sdk-dotnet/issues/76)) ([159227a](https://github.com/viuteam/emporix-sdk-dotnet/commit/159227a5777d1585ce5202bffe1cd42c06abf73c))

## [0.11.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.11.0...v0.11.1) (2026-10-09)


### Fixed

* sync generated types with upstream Emporix specifications ([#72](https://github.com/viuteam/emporix-sdk-dotnet/issues/72)) ([6dfac9b](https://github.com/viuteam/emporix-sdk-dotnet/commit/6dfac9be6a1d70b33e8495c89708638860c3b351))

## [0.11.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.10.0...v0.11.0) (2026-10-09)


### Added

* export and import search index configuration ([#70](https://github.com/viuteam/emporix-sdk-dotnet/issues/70)) ([3f18935](https://github.com/viuteam/emporix-sdk-dotnet/commit/3f189356d6abe6ee904e32f96935edd075a7a4d0))

## [0.10.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.9.2...v0.10.0) (2026-10-08)


### ⚠ BREAKING CHANGES

* OrderV2Models.TaxValues.Name is now string instead of LocalizedString, and OrderV2Models.ExternalFee.Name is LocalizedString instead of JsonElement.

### Added

* add the search service ([#68](https://github.com/viuteam/emporix-sdk-dotnet/issues/68)) ([d0d5931](https://github.com/viuteam/emporix-sdk-dotnet/commit/d0d59311bc821b8a04baf044c90dbe50bf91a32d))

## [0.9.2](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.9.1...v0.9.2) (2026-10-07)


### Fixed

* sync generated types with upstream Emporix specifications ([#66](https://github.com/viuteam/emporix-sdk-dotnet/issues/66)) ([db0fd38](https://github.com/viuteam/emporix-sdk-dotnet/commit/db0fd386cbae98b7198364ff9bcb8d3b2c5eaa78))

## [0.9.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.9.0...v0.9.1) (2026-10-02)


### Fixed

* sync generated types with upstream Emporix specifications ([#64](https://github.com/viuteam/emporix-sdk-dotnet/issues/64)) ([a370a97](https://github.com/viuteam/emporix-sdk-dotnet/commit/a370a97213496decce2f336ce73975ffbf9f61ab))

## [0.9.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.8.0...v0.9.0) (2026-10-01)


### ⚠ BREAKING CHANGES

* thirteen methods return different types. QuoteService.GetHistoryAsync returns IReadOnlyList<QuoteHistoryEntry>. CategoryAssignmentOperations.CreateManyAsync and BulkUpsertByReferenceAsync return IReadOnlyList<BulkAssignmentResult>. CustomInstanceOperations CreateManyAsync, ReplaceManyAsync, UpdateManyAsync and DeleteManyAsync return IReadOnlyList<BulkResponseEntry>. ConfigurationService.ListClientsAsync and SiteService.ListShortAsync return IReadOnlyList<string>. ShippingService.GenerateDeliveryCyclesAsync returns string?. CartService.SearchAsync returns PaginatedItems<CartGetAll>. WebhookService.ListAsync returns IReadOnlyList<WebhookConfigListItem> and WebhookService.GetAsync returns WebhookConfig?. The old types threw on a non-empty answer, kept nothing of a searched cart but its id, or kept nothing of a webhook configuration at all.

### Fixed

* read thirteen answers into the types their specifications declare ([#60](https://github.com/viuteam/emporix-sdk-dotnet/issues/60)) ([969f260](https://github.com/viuteam/emporix-sdk-dotnet/commit/969f2605946610196e90cc0d1812c39c6f609650))
* repair five response declarations and a duplicate key in the vendored specifications ([#61](https://github.com/viuteam/emporix-sdk-dotnet/issues/61)) ([9bba915](https://github.com/viuteam/emporix-sdk-dotnet/commit/9bba915b114e9a660aff1b032f975fd1a79c2677))


### Dependencies

* Bump coverlet.collector and 4 others ([#57](https://github.com/viuteam/emporix-sdk-dotnet/issues/57)) ([0343dca](https://github.com/viuteam/emporix-sdk-dotnet/commit/0343dca39358f0eac68ccda07ecacec5e04f34af))
* Bump Microsoft.Extensions.Logging.Abstractions from 10.0.11 to 10.0.12 ([#58](https://github.com/viuteam/emporix-sdk-dotnet/issues/58)) ([9cdf48a](https://github.com/viuteam/emporix-sdk-dotnet/commit/9cdf48adfee2a0dbd23f90d2e5e5b355064c484d))
* Bump Microsoft.Extensions.Options from 10.0.11 to 10.0.12 ([#59](https://github.com/viuteam/emporix-sdk-dotnet/issues/59)) ([590c4ac](https://github.com/viuteam/emporix-sdk-dotnet/commit/590c4acf62586dcc04ce9112ab1e9d1d76a3b69d))

## [0.8.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.7.0...v0.8.0) (2026-10-01)


### ⚠ BREAKING CHANGES

* BaseConfiguration.Value and ChatStreamToolResultData.Output are JsonElement? instead of object, so a plain string no longer assigns directly. Pass a JsonElement instead.
* CartService.AddItemAsync returns CreatedCartItem instead of CartItemResponse. Read the new item's id from ItemId. Id, Price, Product and the other fields of the priced item were never filled by this call; GetItemAsync returns them. Yrn and AdditionalProperties remain.

### Added

* run a chain of cart commands in one request ([#53](https://github.com/viuteam/emporix-sdk-dotnet/issues/53)) ([141ca71](https://github.com/viuteam/emporix-sdk-dotnet/commit/141ca715cdf854f9c9d793b50584bef1e1df9f5f))


### Fixed

* return the id of an item added to a cart ([#54](https://github.com/viuteam/emporix-sdk-dotnet/issues/54)) ([bc6f465](https://github.com/viuteam/emporix-sdk-dotnet/commit/bc6f465402b6b7fbda07170cc6e6b24528ffad1c))
* sync generated types with upstream Emporix specifications ([#51](https://github.com/viuteam/emporix-sdk-dotnet/issues/51)) ([bca5e4f](https://github.com/viuteam/emporix-sdk-dotnet/commit/bca5e4f093acce318576c13e292325993221b514))
* write a configuration value that is an object or an array ([#55](https://github.com/viuteam/emporix-sdk-dotnet/issues/55)) ([294edc1](https://github.com/viuteam/emporix-sdk-dotnet/commit/294edc187fdb3fd0ffde9e8869cc8fb8d4c7f132))

## [0.7.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.6.0...v0.7.0) (2026-09-28)


### ⚠ BREAKING CHANGES

* AiService.ReuseAttachmentAsync returns the attachment and the session instead of nothing, and its session id is optional. StartRunAsync on the import service takes two new optional parameters before auth, so a call that passes auth or the cancellation token by position must name them. The import stream lost TargetDeleteSubscriptionEnabled and OnTargetReappear, and the enum ImportStreamOnTargetReappear is gone, because Emporix removed both fields.
* client.PickPack, PickPackService and every type in Viu.Emporix.PickPackModels are removed. The endpoints behind them no longer exist.

### Added

* remove the Pick-Pack service, which Emporix has retired ([#45](https://github.com/viuteam/emporix-sdk-dotnet/issues/45)) ([15de498](https://github.com/viuteam/emporix-sdk-dotnet/commit/15de49897be5227f1513c987cb4f87450765c210))
* segment groups, import diagnostics and direct media uploads ([#47](https://github.com/viuteam/emporix-sdk-dotnet/issues/47)) ([6e8e683](https://github.com/viuteam/emporix-sdk-dotnet/commit/6e8e683247211326e2f34b5d459479082b1aecf5))


### Fixed

* send and read the declared value of a nullable enum ([#46](https://github.com/viuteam/emporix-sdk-dotnet/issues/46)) ([723c492](https://github.com/viuteam/emporix-sdk-dotnet/commit/723c49216297e78c4de5a3747935e7b81ba3041d))

## [0.6.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.5.0...v0.6.0) (2026-09-11)


### Added

* reuse an attachment an agent session already holds ([#42](https://github.com/viuteam/emporix-sdk-dotnet/issues/42)) ([32cad20](https://github.com/viuteam/emporix-sdk-dotnet/commit/32cad2073f101be18dc9d112422cbe0fb53d8549))


### Documentation

* say that the known gaps are deprecations, not a backlog ([#43](https://github.com/viuteam/emporix-sdk-dotnet/issues/43)) ([255b53a](https://github.com/viuteam/emporix-sdk-dotnet/commit/255b53a1b0bf27760544a7152067d94ea2c64388))

## [0.5.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.4.2...v0.5.0) (2026-09-10)


### Added

* patch a media asset, and repair attaching one to a product ([#37](https://github.com/viuteam/emporix-sdk-dotnet/issues/37)) ([35ac077](https://github.com/viuteam/emporix-sdk-dotnet/commit/35ac07706d4afe23f843c0f8abf22cfbaaabf694))


### Fixed

* send the enum value the specification declares ([#36](https://github.com/viuteam/emporix-sdk-dotnet/issues/36)) ([ffa8b12](https://github.com/viuteam/emporix-sdk-dotnet/commit/ffa8b1206c8598bdae77f361af1c2bc63c61dc4c))

## [0.4.2](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.4.1...v0.4.2) (2026-09-09)


### Fixed

* sync generated types with upstream Emporix specifications ([#34](https://github.com/viuteam/emporix-sdk-dotnet/issues/34)) ([5406de1](https://github.com/viuteam/emporix-sdk-dotnet/commit/5406de18afca690a7b2363927b99590806f40b89))

## [0.4.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.4.0...v0.4.1) (2026-09-07)


### Fixed

* sync generated types with upstream Emporix specifications ([#32](https://github.com/viuteam/emporix-sdk-dotnet/issues/32)) ([89d339d](https://github.com/viuteam/emporix-sdk-dotnet/commit/89d339dbe870c72a08be70527634ce5c337a3b51))

## [0.4.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.3.3...v0.4.0) (2026-09-04)


### ⚠ BREAKING CHANGES

* CreateAsync takes IEmporixQuoteCreation rather than QuoteCreateRequest. Existing source keeps compiling, since the concrete type converts to its interface implicitly, but the signature changed and a consumer has to recompile.
* twenty-six generated types are renamed, and six nested enums with them. Anonymous becomes BundledProduct, SalePrice, ProductMediaFile, PatchOperation, BulkResponseEntry and so on, per service. Exactly four call sites in this repository referenced any of them, all in product tests written last week; a consumer that named one has the same edit to make.
* UpdateAsync takes ProductPartialUpdate rather than BasicProductUpdate. The two are unrelated classes, so every PATCH call needs editing. The old signature sent a schema the specification does not declare, and keeping it beside the new one would trip RS0026 and need a renamed sibling, so the break is taken rather than carried forward.

### Added

* let a quote be created from a cart ([#31](https://github.com/viuteam/emporix-sdk-dotnet/issues/31)) ([85a4194](https://github.com/viuteam/emporix-sdk-dotnet/commit/85a4194c858295114318afe5adb58d1f79565165))
* name the schemas the generator called Anonymous ([#28](https://github.com/viuteam/emporix-sdk-dotnet/issues/28)) ([c316d4d](https://github.com/viuteam/emporix-sdk-dotnet/commit/c316d4d20ff26141f88c1c4b9e2b7a5cbea5d2e1))
* read an unlisted enum value as null instead of failing the response ([#29](https://github.com/viuteam/emporix-sdk-dotnet/issues/29)) ([7adf2fc](https://github.com/viuteam/emporix-sdk-dotnet/commit/7adf2fc2aa05d4831c425afbf33aa32e9472dbf1))
* resolve the product type on reads ([#25](https://github.com/viuteam/emporix-sdk-dotnet/issues/25)) ([7937a59](https://github.com/viuteam/emporix-sdk-dotnet/commit/7937a59799ca37635ce9d5482c6816cc60409ec2))
* walk the catalogue and a parent's variants with the type resolved ([#30](https://github.com/viuteam/emporix-sdk-dotnet/issues/30)) ([212deb0](https://github.com/viuteam/emporix-sdk-dotnet/commit/212deb07184794eb66ff83a72e78d3a70188a858))
* write products as their own type ([#26](https://github.com/viuteam/emporix-sdk-dotnet/issues/26)) ([6735461](https://github.com/viuteam/emporix-sdk-dotnet/commit/673546171ac47b8f0df134c94235b14cf944ae37))


### Documentation

* add a contributing guide ([#23](https://github.com/viuteam/emporix-sdk-dotnet/issues/23)) ([a686ab9](https://github.com/viuteam/emporix-sdk-dotnet/commit/a686ab995a28d0ad609dd3325bcdd96073f90895))
* answer both write questions against the live tenant ([#27](https://github.com/viuteam/emporix-sdk-dotnet/issues/27)) ([98a6c90](https://github.com/viuteam/emporix-sdk-dotnet/commit/98a6c903ecfcf615098abfb86524d663a5521830))

## [0.3.3](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.3.2...v0.3.3) (2026-09-03)


### Fixed

* compare credential set names without regard to case ([4bff5b1](https://github.com/viuteam/emporix-sdk-dotnet/commit/4bff5b1ed71afbec1bb506f5d8fd0fb7df50bae8))
* compare credential set names without regard to case ([762b993](https://github.com/viuteam/emporix-sdk-dotnet/commit/762b993291dfedbe55fa37bdf6d11f193abde96d))
* reject a custom credential set named like the default ([c1b623a](https://github.com/viuteam/emporix-sdk-dotnet/commit/c1b623a9acec42694af57628388228e85c946715))
* reject a custom credential set named like the default ([3d8c329](https://github.com/viuteam/emporix-sdk-dotnet/commit/3d8c329a58a6313b22beb5151bdcd1910b925069))


### Documentation

* record that only squash merges are allowed, and why ([#22](https://github.com/viuteam/emporix-sdk-dotnet/issues/22)) ([43fa194](https://github.com/viuteam/emporix-sdk-dotnet/commit/43fa19423c5963a1283c00c6ec9c9f83d3683347))


### Dependencies

* Bump the development group with 3 updates ([f6612da](https://github.com/viuteam/emporix-sdk-dotnet/commit/f6612da0290faa16e60eff92076feadb92d8bd53))

## [0.3.2](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.3.1...v0.3.2) (2026-09-03)


### Fixed

* give the mixin tool a readme and the rest of its package metadata ([0e39706](https://github.com/viuteam/emporix-sdk-dotnet/commit/0e39706a8de14137d7bfb2c0d24c4a5ccfb51f13))
* give the mixin tool a readme and the rest of its package metadata ([46b6f19](https://github.com/viuteam/emporix-sdk-dotnet/commit/46b6f19b3a982e57a1f6c4d2c751e97531010107))

## [0.3.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.3.0...v0.3.1) (2026-09-03)


### Fixed

* give the mixin tool the same version as the library ([53555a6](https://github.com/viuteam/emporix-sdk-dotnet/commit/53555a667b46334d00349dec6e06f6ec87f7a65f))
* give the mixin tool the same version as the library ([9b01412](https://github.com/viuteam/emporix-sdk-dotnet/commit/9b01412377c944cc986fd1e9b2365be517271119))

## [0.3.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.2.1...v0.3.0) (2026-09-03)


### ⚠ BREAKING CHANGES

* SchemaService.ListAsync returns PaginatedItems rather than IReadOnlyList, and takes a query plus paging parameters.

### Added

* add mixin filter conditions ([9f976da](https://github.com/viuteam/emporix-sdk-dotnet/commit/9f976da7567722bfb41227a8c4b90f3332e46c03))
* add the mixin sync tool skeleton ([2cd3729](https://github.com/viuteam/emporix-sdk-dotnet/commit/2cd3729898ad300977dd9b0b0249f40019ccd201))
* assemble mixin values and schema urls for writing ([0fe0946](https://github.com/viuteam/emporix-sdk-dotnet/commit/0fe09469a78d7868a39c4ab8372f9bf934a8f8ba))
* build type-safe q filters over mixin attributes ([c3c3218](https://github.com/viuteam/emporix-sdk-dotnet/commit/c3c321881471756e22011f2e522ceaf4eca18dcb))
* convert schema attributes to json schema as a fallback ([f57f345](https://github.com/viuteam/emporix-sdk-dotnet/commit/f57f345dc24dd79b41f797fcfd4aa23d69215451))
* detect mixin schema drift for ci ([b54aee3](https://github.com/viuteam/emporix-sdk-dotnet/commit/b54aee3b49cf639e614977b15f021770c6d228b2))
* gate compound mixin queries by target service ([0cfdd6c](https://github.com/viuteam/emporix-sdk-dotnet/commit/0cfdd6c9886f27a153a0a284a4210e380693867d))
* generate typed mixins with one namespace and context each ([b7d0c7a](https://github.com/viuteam/emporix-sdk-dotnet/commit/b7d0c7a3d20ded5baa5f2911923af1f739fc9ee8))
* page the schema listing ([3857c9a](https://github.com/viuteam/emporix-sdk-dotnet/commit/3857c9a2487e14af82c967c1fc5cd9dfcd38e969))
* pull mixins from a tenant's schema service ([9778136](https://github.com/viuteam/emporix-sdk-dotnet/commit/977813606a2fdec149e331cfddfc90dbaea19a8d))
* read typed mixin values off an entity ([7cc5e6b](https://github.com/viuteam/emporix-sdk-dotnet/commit/7cc5e6b5a275b5a65acd743d8928df6470bd725a))
* track mixin schema state in a lockfile ([40a3c8f](https://github.com/viuteam/emporix-sdk-dotnet/commit/40a3c8f8e8ecb5757a94e8e85a0cf4385ff212ff))


### Documentation

* design typed mixin support and correct the source generator claim ([00a5139](https://github.com/viuteam/emporix-sdk-dotnet/commit/00a513939bceb87657984742ba9d4ef567e35e4a))
* document the mixin tooling and pack it ([4f47aa1](https://github.com/viuteam/emporix-sdk-dotnet/commit/4f47aa1e09d6ae7401daf0c8e280bf284533cb33))
* plan the mixin implementation in fourteen tasks ([28f6b09](https://github.com/viuteam/emporix-sdk-dotnet/commit/28f6b0940404a92800c3613f1e3dc6883da5e5fc))

## [0.2.1](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.2.0...v0.2.1) (2026-09-02)


### Fixed

* release-please built no release for the merged 0.2.0 pull request ([9ada8fa](https://github.com/viuteam/emporix-sdk-dotnet/commit/9ada8fa09a2ef05ffd2a4a76464652ed3585de97))
* release-please built no release for the merged 0.2.0 pull request ([e100e9a](https://github.com/viuteam/emporix-sdk-dotnet/commit/e100e9aa63e7b369daf02004fc392b8d50fc61a6))
* sync generated types with upstream Emporix specifications ([dbce1a5](https://github.com/viuteam/emporix-sdk-dotnet/commit/dbce1a54152f7ba02d0235a79307c8798d6a0c35))
* sync generated types with upstream Emporix specifications ([5488ed7](https://github.com/viuteam/emporix-sdk-dotnet/commit/5488ed7e76bd3368f22a6f4ba3dd61752cb79788))

## [0.2.0](https://github.com/viuteam/emporix-sdk-dotnet/compare/v0.1.0...v0.2.0) (2026-09-02)


### Added

* add the import schedule delete, and check coverage both ways ([b18c919](https://github.com/viuteam/emporix-sdk-dotnet/commit/b18c919d0f829a4d64e593129f93d53185f3f9cd))


### Fixed

* sync generated types with upstream Emporix specifications ([809e599](https://github.com/viuteam/emporix-sdk-dotnet/commit/809e599673d46414df79228444b0eaff5823af9d))


### Documentation

* add CLAUDE.md ([1e099bb](https://github.com/viuteam/emporix-sdk-dotnet/commit/1e099bb292d3eabdd2756cb274f2f88414c6be4f))

## 0.1.0

### Added

- `Imports.DeleteScheduleAsync`, for the `DELETE` on a configuration's schedule
  that an upstream sync added.

- `AddEmporix(IConfiguration)` alongside the delegate overload, so the options can
  be bound from `appsettings.json` and its per-environment layers without writing
  the `Bind` line by hand. Bound by the configuration binding source generator
  rather than by reflection, which is what keeps the package's AOT promise
  ([ADR-0004](docs/adr/0004-aot-trimming.md)) intact.

- Seven services that complete a checkout: `Taxes`, `Fees`, `Coupons`,
  `Payments`, `Shipping`, `Returns` and `Invoices` — 101 operations. Nineteen of
  the 48 Emporix services are now covered.
- Grouped operations for the new services: `Payments.Modes`,
  `Shipping.ForSite(site)`, `Shipping.DeliveryTimes`, `Coupons.Redemptions(code)`,
  `Fees.ForItem(yrn)` and `Fees.ForProduct(id)`.
- Seven B2B services: `LegalEntities`, `ContactAssignments`, `Locations`,
  `CustomerAdmin`, `Approvals`, `Quotes` and `Segments` — 84 operations, and
  what `Orders.ListForLegalEntityAsync` and `Checkout.PlaceOrderFromQuoteAsync`
  had been pointing at with nothing behind them. Twenty-six of the 48 Emporix
  services are now covered.
- Grouped operations for those: `Segments.Customers(id)`, `Segments.Items(id)`,
  `Quotes.Reasons` and `CustomerAdmin.AddressesOf(number)`.
- Twelve platform services: `Iam`, `Schemas`, `Sites`, `Vendors`, `Currencies`,
  `Countries`, `Webhooks`, `Units`, `SequentialIds`, `Configuration` and
  `SessionContext` — 159 operations. Thirty-seven of the 48 Emporix services are
  now covered.
- Grouped operations for those: `Iam.Users`, `Iam.Groups`, `Iam.AccessControls`,
  `Schemas.CustomEntities`, `Schemas.InstancesOf(type)`, `Sites.MixinsOf(code)`
  and `Configuration.ForClient(id)`.
- The last nine services: `Imports`, `Indexing`, `PickPack`, `ShoppingLists`,
  `RewardPoints`, `Ai`, `RagIndexer`, `CloudFunctions` and `AuditLogs` — 124
  operations. **Every Emporix service is now covered**: 47 properties on the
  client over 665 public calls, and every one of the Node SDK's 49 service
  facades has an equivalent here.
- The `audit-logs-changelog` specification, which had never been vendored. Its
  absence is why `AuditLogs` was missing from every earlier wave.
- Grouped operations for the AI service: `Ai.Agents`, `Ai.Templates`, `Ai.Tools`,
  `Ai.Tokens`, `Ai.OAuths`, `Ai.McpServers`, `Ai.Conversations`, `Ai.Jobs` and
  `Ai.Logs`.
- `EmporixPolling.WaitForAsync` for the endpoints that answer with a job rather
  than a result — imports, reindexing, invoice generation, asynchronous chats.
  Growing interval, a ceiling on it, and a timeout distinct from cancellation
  ([ADR-0008](docs/adr/0008-long-running-jobs.md)).
- Streaming for the two endpoints that have it — `Imports.StreamEventsAsync` and
  `Ai.ChatStreamAsync`. Both hand back the response unread; `net10.0` already
  ships the parser ([ADR-0007](docs/adr/0007-streaming.md)).
- `AiPatchOperation`, the SDK's own type for the AI service's `PATCH` bodies. The
  specification leaves the operation object untitled, so the generated name is
  `Anonymous` — no name for a public signature.

### Fixed

- `Availability.CreateAsync` posted to `/availability/{tenant}/availability`, a
  path the API does not have, so it can never have worked. It now addresses the
  product and the site, as the specification requires, which changes its
  signature. Found by teaching the specification check to read the two thirds of
  the call sites it had been unable to see.

- Localized fields declared inline are now typed as `LocalizedString`. The
  pipeline only recognised the union when a specification named it and
  referenced it; the tax service spells it out on the property, so `taxClass.name`
  shipped typed as a map and **reading a tax configuration threw** against a
  tenant that stores a plain string.
- Localized fields nested inside another object or an array are found too. The
  path is now resolved through the generated code, which is the only place that
  knows NSwag called the nested class `Zone2` — `QuoteResponseItem.zone.name` was
  typed `string` and would have broken any shipping quote whose zone name is not
  translated.
- A localized property the pipeline cannot find in the generated code is now
  reported instead of silently skipped. That silence is what let the two defects
  above ship.
- Enums are annotated for string serialization on the type rather than on each
  property. NSwag leaves a `TODO` where a property is a *collection* of enums, so
  `["customer"]` could not be read into `ICollection<RequiredScopes>` and **the AI
  agent list failed entirely**. Six properties across two services were affected.
- Properties whose schema is a union of several object types are typed as
  `JsonElement`. NSwag resolves such a union to its first branch: an agent using
  `provider: openai` could not be read, because the generated type only admits
  `emporix_openai` — a value the specification's own examples contradict. Four
  properties, all provider configurations.
- Shopping-list timestamps parse. The specification declares them as
  `{epochSecond, nano}`; the API sends ISO-8601, so **no shopping list could be
  read at all**.
- `Imports` pages from zero with `page` and `size`. Every other service in the
  SDK counts from one with `pageNumber` and `pageSize`; using the usual spelling
  here skips the first page without an error.
- The AI service's `PUT` responses no longer come back empty. The specification
  declares `IdResponse` as `{ "id": … }`, but the generator emits that type
  without its property, so five calls would have reported `null` for a resource
  they had just created. The SDK declares the shape itself.
- Reads of AI tools and MCP servers hand back `JsonElement` rather than a wrong
  type. Both are four-way and two-way unions with no discriminator the generator
  can act on, and it had collapsed each to its first alternative — a Teams tool
  read as a Slack tool would have lost its configuration silently. Writes stay
  typed, one method per kind.
- The generation pipeline keeps the meaningful name when dissolving an alias
  over an untitled schema. NSwag calls a schema it cannot title `Anonymous2`,
  and the resolver was dissolving the named alias into it — which put
  `Anonymous2` in a public signature.
- The generation pipeline renames generated types that differ only in letter
  case. The shipping specification defines both `MetaData` and `Metadata`, which
  collide in a case-insensitive file name and made the JSON source generator
  abort — silently taking every other serialization context in the assembly with
  it.

### Notes

- No sequential-identifier call is ever retried. Taking the next number consumes
  it, and a retry leaves a gap in a sequence that is usually expected to have
  none.
- No payment call is ever retried. Emporix offers no idempotency key on
  authorize, capture, refund or cancel, so a retry cannot be made safe.
- `Fees.SearchByProductsAsync` takes the product ids as a single string, not a
  list. The specification types the field that way despite the plural name, and
  neither it nor the published documentation says how several ids are encoded
  inside it. Passing the value through verbatim beats guessing a separator; use
  `SearchByProductAsync`, which is fully specified.

## 0.1.0-preview.1 — never published

Written as the first prerelease and superseded before it went out: the tag was
cut locally and never pushed, so no such version exists on nuget.org. Kept
because it is the honest record of what the package looked like after wave 1, and
everything in it ships as part of 0.1.0.

The first prerelease. The core is complete, and so are twelve of the 48 Emporix
services — each with the full set of operations the API offers for it, 193 in
all. The remaining 36 services have no facade yet; their generated types ship in
the package. See
[docs/analysis.md](docs/analysis.md#actual-coverage-2026-08-31).

### Added

- `EmporixClient` as the entry point, usable with dependency injection through
  `services.AddEmporix(...)` or standalone through its public constructor.
- `AuthContext` per call — anonymous, service, customer and raw tokens. One client
  instance safely serves many concurrent users.
- `DefaultTokenProvider` with a per-credential-set token cache, single-flight
  acquisition, and anonymous session renewal that preserves the `sessionId`.
- Retry for 5xx and 429 with exponential backoff and jitter, honouring
  `Retry-After`. `POST` and `PATCH` are only retried when a call declares itself
  repeatable.
- An exception hierarchy under `EmporixException`, split into
  `EmporixApiException` (Emporix responded) and `EmporixTransportException` (the
  request never arrived). Both Emporix error formats are parsed, including the
  gateway format used for 401.
- A correlation id on every request and on every failure, including failures from
  the token endpoints.
- Pagination with three-tier next-page detection and `IAsyncEnumerable` walking
  through `ListAllAsync`.
- Twelve services on `EmporixClient`:
  - `Products` — reads, search including name search, bulk fetch by id and code
    with automatic chunking, variant listing, and the full write surface.
  - `Categories` — categories, the category tree, and assignments.
  - `Brands`, `Labels`, `Catalogs` — the catalog metadata.
  - `Carts` — carts, items, coupons and validation.
  - `Customers` — sign-up, sign-in, session refresh, profile and addresses.
  - `Prices` — prices, context-aware and explicit matching, price models and
    price lists, with bulk operations throughout.
  - `Availability` — stock per site, with an opt-in reading of «no record» as
    available.
  - `Checkout` — placing an order, deliberately never marked repeatable.
  - `Orders` and `SalesOrders` — the shopper's own orders and the
    administrative collection, kept apart because Emporix does.
  - `Media` — assets, uploads, links, downloads and product attachment.
- Native AOT compatibility throughout; serialization is source-generated.
- A generation pipeline (`tools/Viu.Emporix.SpecSync`) that downloads all 43
  Emporix specifications, repairs known defects, records a sha256 manifest and
  regenerates the types.

[0.1.0]: https://github.com/viuteam/emporix-sdk-dotnet/releases/tag/v0.1.0
