# A delivery address without a name stops the branch sync of its company (P41) — spec

**Date:** 2027-01-02. **Tier 2.** **Status:** reviewed, approved and applied 2027-01-02. In the repository the whole suite passes (2,879). The dev-site run (§6) passed the same day, T0–T6. **Closed 2027-01-02** (plugin reference §18). **Open item:** P41, closed (plugin reference §7).
**Version:** the plugin stays at `2026_12_23_DATA_2.6`. There is nothing to install: build and restart are enough, here and on the client's server.

**How to read the changes (§4).** There are five, one per file, and the numbers are the apply order. A file with several blocks lists them from the bottom of the file to the
top, so no block moves the lines of the next. Every block is **FIND → REPLACE WITH**, whole lines. Build once, after change 5.

---

## 1. What happens today

On the client's site, the branch sync of 31 December ended in *Done (errors)* with one error, for one company:

> Failed to fetch delivery addresses of Odoo company '…' (ID …): Failed to fetch delivery addresses for partner …

None of that company's delivery addresses were synced. Its head office and the other companies were.

**The cause we can prove.** Odoo requires a name only for a contact of type "contact" (`res.partner`, constraint `_check_name`, the same in Odoo 19 and 20). A delivery address can be saved
without one, and Odoo then sends `false` instead of a text. The plugin accepts `false` for the street, the city and the other texts of a contact, but not for the name. It reads all the
addresses of a company in one go, so one without a name loses them all.

**What we have not seen.** Nobody has told us yet what that company's addresses look like in Odoo. A dropped connection gives the same message, because the plugin hides the real reason and leaves
*Full message* empty. The change covers both: an address without a name is synced, and any other failure says what it was.

A linked **company** without a name would stop its whole store. That is rare: Odoo requires the name unless somebody changed the type of the company's contact.

## 2. What changes

1. **An address without a name becomes a branch.** It is called after its company and city: "Acme - Brisbane". Without a city it takes the street; without either, its Odoo id ("Acme - Odoo 301").
   The company field of the branch's address gets the same name. A company without a name is called after its store in the same way.
2. **A branch that already has a name in nop keeps it.** If somebody empties the name in Odoo, the branch does not change its name. A name typed in nop for such a branch stays too, until Odoo has one.
3. **The log asks for the name.** A warning on each sync, while the contact is active: *"Odoo contact 301 has no name, so its branch is called 'Acme - Brisbane'. Give the contact a name in Odoo and sync again."*
   A warning does not turn the sync red; only errors do. Once the name is in Odoo, the next sync renames the branch.
4. **One contact that cannot be read no longer stops the others.** Companies and delivery addresses are read one by one, as products already are. The unreadable one is an error in the log, with its Odoo id and
   the field, and counts as *Skipped*. When it is a company, its delivery addresses are not synced either.
5. **An error says why.** The message adds what caused the failure, for example *"An error occurred while sending the request. The response ended prematurely."*, and *Full message* has the technical details. This is for the
   five places where the branch sync catches a failure.

An eStore delivery address (a packname's, a customer's) and an archived address that was never synced still make no branch, and give no warning.

**Wider than what you asked, in three points:**

- The change covers the companies as well as the addresses, because they are the same kind of contact read by the same code.
- The reason and the details are for all five errors of the branch sync, not only this one.
- Change 2 is one line in a class the product sync also uses. It adds the field to an error that did not say it. It does not change what can be read.

### 2.1 Limits

- **Two addresses without a name in the same city get the same branch name.** Each is still its own branch, with its own address. Naming them in Odoo fixes it. I did not add the street to every name, because the names would be long to
  avoid a rare case.
- **Copies keep the first name.** When a branch is renamed, its packname list keeps the old name (in stores that name lists after the branch), and so does the company field of the customers' own copies of its address. It is so today for any renamed
  branch. So it is better to type the name in Odoo before the first sync.
- **Only the branch sync changes.** The other syncs read stores, departments, products and attributes, and I did not look for the same fault in them.

## 3. Checked before writing this

- The tests run the real sync against a fake Odoo that answers over HTTP. On today's code, an address without a name gives the client's error, and all 18 new cases fail.
- With the change, the whole suite passes: 2,879, with the 18 new ones. This was in a copy of the repository.
- Only the branch sync and the tests call the two reads that change their result.
- No service registration changes, and no view changes. The views were not compiled, because none uses these classes.
- The blocks of §4 were applied by a script to the files as they are now, and the result is the tested code.
- **Independent review:** it found no fault that breaks the sync. From it came point 2 of §2, the cause added to the message in point 5, change 2 and five of the tests. These were written after the review, so only the tests have checked them.

---

## 4. The changes

### Change 1 — The name can be empty

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooPartnerResponse.cs`
**Depends on:** nothing.

**FIND** (lines 12–15)

```csharp
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }
```

**REPLACE WITH**

```csharp
    public int Id { get; set; }

    /// <summary>
    /// The contact's name; null when it has none. Odoo requires a name only of a contact of type "contact", so a delivery
    /// address can be saved without one.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonConverter(typeof(StringOrFalseJsonConverter))]
    public string Name { get; set; }
```

### Change 2 — An unreadable country or state says which field it is

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Models/Responses/OdooMany2OneConverter.cs`
**Depends on:** nothing.

**FIND** (lines 26–28)

```csharp
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException("Expected array for Many2One field.");

```

**REPLACE WITH**

```csharp
        if (reader.TokenType != JsonTokenType.StartArray)
            // No message, so the exception carries the JSON path (see StringOrFalseJsonConverter).
            throw new JsonException();

```

### Change 3 — The two reads give back what could not be read: contract

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/IOdooApiService.cs`
**Depends on:** nothing.

**FIND** (lines 88–99)

```csharp
    /// only when <see cref="HasFieldAsync"/> found the field, since Odoo refuses a request naming a field it does not have.</param>
    /// <returns>List of delivery address partners.</returns>
    Task<List<OdooPartnerResponse>> GetDeliveryAddressesAsync(int parentPartnerId, bool readAddressType);

    /// <summary>
    /// Retrieves the given res.partner records (including archived ones), e.g. a store's companies,
    /// which map to nopCommerce head-office Branches.
    /// </summary>
    /// <param name="partnerIds">The Odoo res.partner IDs.</param>
    /// <returns>The partners that exist; ids that no longer exist in Odoo are simply absent.</returns>
    Task<List<OdooPartnerResponse>> GetPartnersByIdsAsync(IList<int> partnerIds);

```

**REPLACE WITH**

```csharp
    /// only when <see cref="HasFieldAsync"/> found the field, since Odoo refuses a request naming a field it does not have.</param>
    /// <returns>The delivery addresses, read one by one: one Odoo returned in an unexpected shape is in the errors, not thrown.</returns>
    Task<OdooRecordPage<OdooPartnerResponse>> GetDeliveryAddressesAsync(int parentPartnerId, bool readAddressType);

    /// <summary>
    /// Retrieves the given res.partner records (including archived ones), e.g. a store's companies,
    /// which map to nopCommerce head-office Branches.
    /// </summary>
    /// <param name="partnerIds">The Odoo res.partner IDs.</param>
    /// <returns>The partners that exist, read one by one: one Odoo returned in an unexpected shape is in the errors, not
    /// thrown. Ids that no longer exist in Odoo are in neither list.</returns>
    Task<OdooRecordPage<OdooPartnerResponse>> GetPartnersByIdsAsync(IList<int> partnerIds);

```

### Change 4 — The two reads, contact by contact

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/OdooApiService.cs`
**Depends on:** 1 and 3.

**4.1 — FIND** (lines 710–714)

```csharp
            throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

        return JsonSerializer.Deserialize<List<OdooPartnerResponse>>(content, _jsonOptions)
            ?? new List<OdooPartnerResponse>();
    }
```

**REPLACE WITH**

```csharp
            throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

        return ReadRecordPage<OdooPartnerResponse>(content);
    }
```

**4.2 — FIND** (lines 642–691)

```csharp
    /// <inheritdoc/>
    public async Task<List<OdooPartnerResponse>> GetDeliveryAddressesAsync(int parentPartnerId, bool readAddressType)
    {
        try
        {
            var endpoint = $"{_settings.OdooUrl}/json/2/res.partner/search_read";

            var bodyObj = new
            {
                domain = new object[]
                {
                    new object[] { "parent_id", "in", parentPartnerId },
                    new object[] { "type", "=", "delivery" },
                    // Include archived addresses so their branches can be deactivated in NOP.
                    new object[] { "active", "in", new[] { true, false } }
                },
                // Odoo refuses the whole request when a field does not exist, so the address type is named only
                // when the caller found it.
                fields = readAddressType
                    ? PartnerFields.Append(OdooConstants.PartnerAddressTypeField).ToArray()
                    : PartnerFields
            };

            var json = JsonSerializer.Serialize(bodyObj, _jsonOptions);
            var response = await SendRequestAsync(endpoint, json);
            var content = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

            return JsonSerializer.Deserialize<List<OdooPartnerResponse>>(content, _jsonOptions)
                ?? new List<OdooPartnerResponse>();
        }
        catch (OdooApiException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching delivery addresses for Odoo partner {PartnerId}", parentPartnerId);
            throw new OdooApiException($"Failed to fetch delivery addresses for partner {parentPartnerId}", ex);
        }
    }

    /// <inheritdoc/>
    public async Task<List<OdooPartnerResponse>> GetPartnersByIdsAsync(IList<int> partnerIds)
    {
        if (partnerIds == null || partnerIds.Count == 0)
            return new List<OdooPartnerResponse>();

```

**REPLACE WITH**

```csharp
    /// <inheritdoc/>
    public async Task<OdooRecordPage<OdooPartnerResponse>> GetDeliveryAddressesAsync(int parentPartnerId, bool readAddressType)
    {
        var endpoint = $"{_settings.OdooUrl}/json/2/res.partner/search_read";

        var bodyObj = new
        {
            domain = new object[]
            {
                new object[] { "parent_id", "in", parentPartnerId },
                new object[] { "type", "=", "delivery" },
                // Include archived addresses so their branches can be deactivated in NOP.
                new object[] { "active", "in", new[] { true, false } }
            },
            // Odoo refuses the whole request when a field does not exist, so the address type is named only
            // when the caller found it.
            fields = readAddressType
                ? PartnerFields.Append(OdooConstants.PartnerAddressTypeField).ToArray()
                : PartnerFields
        };

        var json = JsonSerializer.Serialize(bodyObj, _jsonOptions);
        var response = await SendRequestAsync(endpoint, json);
        var content = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
            throw new OdooApiException(ParseOdooError(content) ?? $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}");

        return ReadRecordPage<OdooPartnerResponse>(content);
    }

    /// <inheritdoc/>
    public async Task<OdooRecordPage<OdooPartnerResponse>> GetPartnersByIdsAsync(IList<int> partnerIds)
    {
        if (partnerIds == null || partnerIds.Count == 0)
            return new OdooRecordPage<OdooPartnerResponse>([], []);

```

### Change 5 — The name, the warning and the errors

**File:** `Plugins/Nop.Plugin.Integration.Odoo/Services/BranchSyncService.cs`
**Depends on:** 1, 3 and 4.

**5.1 — FIND** (lines 543–558)

```csharp
                        $"Failed to process Odoo store '{odooStore.Name}' (ID {odooStore.Id}): {ex.Message}",
                        logEventId, "Branch", odooStore.Id, null);
                }
            }

            var result = new BranchSyncResult(true, tally.Created, tally.Updated, tally.Skipped, null);
            await LogInfoAsync(
                $"Branch sync complete: {storesProcessed} store(s) processed; {result.Processed} Odoo partner(s): {result.Created} created, {result.Updated} updated, {result.Skipped} skipped; {storeAddressesSkipped} eStore delivery address(es) not synced as branches.",
                logEventId, "Branch", null, null);

            return result;
        }
        catch (Exception ex)
        {
            await LogErrorAsync($"Branch sync failed: {ex.Message}", logEventId, "Branch", null, null);
            return new BranchSyncResult(false, tally.Created, tally.Updated, tally.Skipped, ex.Message);
```

**REPLACE WITH**

```csharp
                        $"Failed to process Odoo store '{odooStore.Name}' (ID {odooStore.Id}): {ex.Message}",
                        logEventId, "Branch", odooStore.Id, null, ex);
                }
            }

            var result = new BranchSyncResult(true, tally.Created, tally.Updated, tally.Skipped, null);
            await LogInfoAsync(
                $"Branch sync complete: {storesProcessed} store(s) processed; {result.Processed} Odoo partner(s): {result.Created} created, {result.Updated} updated, {result.Skipped} skipped; {storeAddressesSkipped} eStore delivery address(es) not synced as branches.",
                logEventId, "Branch", null, null);

            return result;
        }
        catch (Exception ex)
        {
            await LogErrorAsync($"Branch sync failed: {ex.Message}", logEventId, "Branch", null, null, ex);
            return new BranchSyncResult(false, tally.Created, tally.Updated, tally.Skipped, ex.Message);
```

**5.2 — FIND** (lines 510–530)

```csharp
                                else if (existingBranch != null)
                                {
                                    // Also deactivates the branch when the address is archived in Odoo, and
                                    // re-parents branches created before head offices existed.
                                    if (await UpdateBranchAsync(logEventId, existingBranch, partner, headOffice.Id, allCountries, statesByCountryId))
                                        outcome = SyncOutcome.Updated;
                                }
                                else if (partner.Active)
                                {
                                    var newBranch = await CreateBranchAsync(logEventId, partner, cardCode, nopStoreId.Value, headOffice.Id, allCountries, statesByCountryId);
                                    branchesByCardCode[cardCode] = newBranch;
                                    outcome = SyncOutcome.Created;
                                }
                                // else: archived and never synced — nothing to create, counted as skipped.
                            }
                            catch (Exception ex)
                            {
                                await LogErrorAsync(
                                    $"Failed to sync delivery address '{partner.Name}' (Odoo ID {partner.Id}): {ex.Message}",
                                    logEventId, "Branch", partner.Id, null);
                            }
```

**REPLACE WITH**

```csharp
                                else if (existingBranch != null)
                                {
                                    await NameUnnamedContactAsync(logEventId, partner, existingBranch, company.Name);

                                    // Also deactivates the branch when the address is archived in Odoo, and
                                    // re-parents branches created before head offices existed.
                                    if (await UpdateBranchAsync(logEventId, existingBranch, partner, headOffice.Id, allCountries, statesByCountryId))
                                        outcome = SyncOutcome.Updated;
                                }
                                else if (partner.Active)
                                {
                                    await NameUnnamedContactAsync(logEventId, partner, null, company.Name);
                                    var newBranch = await CreateBranchAsync(logEventId, partner, cardCode, nopStoreId.Value, headOffice.Id, allCountries, statesByCountryId);
                                    branchesByCardCode[cardCode] = newBranch;
                                    outcome = SyncOutcome.Created;
                                }
                                // else: archived and never synced — nothing to create, counted as skipped.
                            }
                            catch (Exception ex)
                            {
                                await LogErrorAsync(
                                    $"Failed to sync delivery address '{partner.Name}' (Odoo ID {partner.Id}): {ex.Message}",
                                    logEventId, "Branch", partner.Id, null, ex);
                            }
```

**5.3 — FIND** (lines 458–485)

```csharp
                                $"Failed to sync Odoo company '{company.Name}' (ID {company.Id}) as a head office: {ex.Message}",
                                logEventId, "Branch", company.Id, null);
                        }
                        finally
                        {
                            tally.Add(companyOutcome);
                        }

                        // Its delivery addresses — only when a head office exists to parent them.
                        if (headOffice == null)
                            continue;

                        List<OdooPartnerResponse> deliveryAddresses;
                        try
                        {
                            deliveryAddresses = await _odooApiService.GetDeliveryAddressesAsync(company.Id, readAddressType);
                        }
                        catch (Exception ex)
                        {
                            // Nothing was retrieved, so there is nothing to count.
                            await LogErrorAsync(
                                $"Failed to fetch delivery addresses of Odoo company '{company.Name}' (ID {company.Id}): {ex.Message}",
                                logEventId, "Branch", company.Id, null);
                            continue;
                        }

                        foreach (var partner in deliveryAddresses)
                        {
```

**REPLACE WITH**

```csharp
                                $"Failed to sync Odoo company '{company.Name}' (ID {company.Id}) as a head office: {ex.Message}",
                                logEventId, "Branch", company.Id, null, ex);
                        }
                        finally
                        {
                            tally.Add(companyOutcome);
                        }

                        // Its delivery addresses — only when a head office exists to parent them.
                        if (headOffice == null)
                            continue;

                        OdooRecordPage<OdooPartnerResponse> deliveryAddresses;
                        try
                        {
                            deliveryAddresses = await _odooApiService.GetDeliveryAddressesAsync(company.Id, readAddressType);
                        }
                        catch (Exception ex)
                        {
                            // Nothing was retrieved, so there is nothing to count.
                            await LogErrorAsync(
                                $"Failed to fetch delivery addresses of Odoo company '{company.Name}' (ID {company.Id}): {ex.Message}",
                                logEventId, "Branch", company.Id, null, ex);
                            continue;
                        }

                        await LogUnreadableContactsAsync(logEventId, deliveryAddresses, $"a delivery address of '{company.Name}'", tally);

                        foreach (var partner in deliveryAddresses.Records)
                        {
```

**5.4 — FIND** (lines 439–442)

```csharp
                                continue;
                            }

                            if (headOffice == null)
```

**REPLACE WITH**

```csharp
                                continue;
                            }

                            await NameUnnamedContactAsync(logEventId, company, headOffice, odooStore.Name);

                            if (headOffice == null)
```

**5.5 — FIND** (lines 415–419)

```csharp
                    // branch. Its delivery addresses (type delivery) are branches beneath it.
                    var companies = await _odooApiService.GetPartnersByIdsAsync(companyIds);

                    foreach (var missingId in companyIds.Except(companies.Select(c => c.Id)))
                        await LogWarningAsync(
```

**REPLACE WITH**

```csharp
                    // branch. Its delivery addresses (type delivery) are branches beneath it.
                    var companyPage = await _odooApiService.GetPartnersByIdsAsync(companyIds);
                    var companies = companyPage.Records;
                    await LogUnreadableContactsAsync(logEventId, companyPage, $"a company of Odoo store '{odooStore.Name}'", tally);

                    var returnedIds = companies.Select(c => c.Id).Concat(companyPage.Errors.Select(error => error.OdooId ?? 0));
                    foreach (var missingId in companyIds.Except(returnedIds))
                        await LogWarningAsync(
```

**5.6 — FIND** (lines 323–327)

```csharp
        _odooLogService.WarningAsync(message, eventId, null, entityType, odooId, nopId);

    private Task LogErrorAsync(string message, int eventId, string entityType, int? odooId, int? nopId) =>
        _odooLogService.ErrorAsync(message, eventId, null, entityType, odooId, nopId);

```

**REPLACE WITH**

```csharp
        _odooLogService.WarningAsync(message, eventId, null, entityType, odooId, nopId);

    /// <summary>
    /// Logs an error. With an exception, its details go to the full message, and what caused it is added to the message:
    /// the HTTP client's own text only says that the request failed.
    /// </summary>
    private Task LogErrorAsync(string message, int eventId, string entityType, int? odooId, int? nopId, Exception exception = null)
    {
        var cause = exception?.GetBaseException();
        if (cause != exception)
            message = $"{message} {cause.Message}";

        return _odooLogService.ErrorAsync(message, eventId, exception?.ToString(), entityType, odooId, nopId);
    }

```

**5.7 — FIND** (lines 88–90)

```csharp
            : branchAddresses.FirstOrDefault();

    /// <param name="parentBranchId">Null for a head office (company); the head office's branch id for a
```

**REPLACE WITH**

```csharp
            : branchAddresses.FirstOrDefault();

    /// <summary>
    /// Gives an Odoo contact without a name the one its branch takes: the name the branch already has, else the owner's
    /// name followed by the contact's city, street or Odoo id, the first there is. A branch needs a name, and Odoo lets a
    /// delivery address be saved without one. While the contact is active, the log asks for its name on every run.
    /// </summary>
    /// <param name="branch">The contact's branch; null when it has none yet</param>
    /// <param name="ownerName">The company of a delivery address; the Odoo store of a company</param>
    private async Task NameUnnamedContactAsync(int eventId, OdooPartnerResponse partner, Branch branch, string ownerName)
    {
        if (!string.IsNullOrWhiteSpace(partner.Name))
            return;

        if (!string.IsNullOrWhiteSpace(branch?.Name))
        {
            partner.Name = branch.Name;
        }
        else
        {
            var place = !string.IsNullOrWhiteSpace(partner.City) ? partner.City.Trim()
                : !string.IsNullOrWhiteSpace(partner.Street) ? partner.Street.Trim()
                : $"Odoo {partner.Id}";
            partner.Name = $"{ownerName} - {place}";
        }

        if (partner.Active)
            await LogWarningAsync(
                $"Odoo contact {partner.Id} has no name, so its branch is called '{partner.Name}'. Give the contact a name in Odoo and sync again.",
                eventId, "Branch", partner.Id, branch?.Id);
    }

    /// <summary>
    /// Reports the contacts Odoo returned in a shape that could not be read, each counted as skipped.
    /// </summary>
    /// <param name="role">What the contacts are, for the log</param>
    private async Task LogUnreadableContactsAsync(int eventId, OdooRecordPage<OdooPartnerResponse> page, string role, SyncTally tally)
    {
        foreach (var error in page.Errors)
        {
            var contact = error.OdooId is { } id ? $"Odoo contact {id}" : "An Odoo contact (id unreadable)";
            await LogErrorAsync($"{contact}, {role}, could not be read, so nothing of it was synced: {error.Message}",
                eventId, "Branch", error.OdooId, null);

            tally.Add(SyncOutcome.Skipped);
        }
    }

    /// <param name="parentBranchId">Null for a head office (company); the head office's branch id for a
```

---

## 5. Tests

I add them together with the changes, because one existing test file does not build without change 4:

- **New:** `Tests/CW.Tests/Integration.Odoo/BranchSyncUnnamedContactTests.cs`, 18 cases: the name from the city, the street and the id; the warning, once per address; a second sync that changes nothing; a name typed later in Odoo; a name
  emptied in Odoo; eStore and archived addresses; a company without a name; an address (a text field and the country) and a company that cannot be read; the reason and the details of a failed request.
- **Changed:** two lines of `BranchSyncChangeTests.cs`, for the new result of the two reads.

After change 5: `dotnet test Tests/CW.Tests` must give 2,879 passed and none failed.

## 6. Test plan on the dev site

With the stand-in for Odoo. I first add one company with its delivery addresses to it; today it has no contacts.

| Step | What is done | Expected |
|---|---|---|
| T0 | Branch sync: one company, one address with a name, one without (city Brisbane) | Three branches. The one without a name is "*company* - Brisbane". One warning, no error, and the sync is not red |
| T1 | The same sync again | All three *Skipped*. The warning again. Nothing saved |
| T2 | The name is typed in Odoo, then a sync. Then it is emptied, and a sync | The branch and the company of its address take that name, with no warning. Then they keep it, and the warning is back |
| T3 | A third address whose postcode cannot be read, then a sync. Afterwards it is taken out of the stand-in | One error with its id and the field (`$.zip`). The other branches are not touched |
| T4 | The stand-in drops the connection when the addresses are asked for | The error says what caused it, and *Full message* has the details. Nothing else changes |
| T5 | *CW Admin › Branches*: the list and the edit page of the branch of T0 | Both open and show the name |
| T6 | The three contacts archived in Odoo, then a sync. nop's log | The three branches are inactive, with no warning. Nothing new in nop's log |

**Side effects:** three test branches stay in one test store, inactive, with their three addresses, and a packname list each if that store makes lists from branches. The sync log keeps the runs. While the branches are active, the
registration form of that store asks for a branch. The Odoo address points to the stand-in during the run and the scheduled task that sends orders is off; both go back at the end.

**On the client's site,** once this is deployed there: run the branch sync and look at that company. Either its addresses are branches now, or the log says what is wrong with them.

## 7. When it closes

The plugin reference gets P41 (closed), a short section on contacts without a name, and the test count; the `Integration.Odoo` row of `CLAUDE.md` §3.2 and the next-chat starter get one line each. This spec moves to `CWPlans/Deprecated/`.
