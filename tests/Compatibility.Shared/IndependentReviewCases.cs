using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Compatibility;

// Optional diagnostics for independent review. These values are compared by
// the reviewer and deliberately do not change the fixed regression oracle.
internal static class IndependentReviewCases
{
    internal static void WriteIfRequested()
    {
        if (Environment.GetEnvironmentVariable("AVARON_REVIEW_OUTPUT") is not { Length: > 0 } path)
            return;
        var results = new Dictionary<string, string[]>
        {
            ["persistence"] = Persistence(),
            ["search.arguments"] = SearchArguments(),
            ["linear.scale"] = LinearScaleCases(),
            ["data.culture"] = ReviewDataContracts.CultureDifferences(),
            ["plain.groups"] = ReviewPlainCases.Groups(),
            ["plain.window-validation"] = ReviewPlainCases.WindowValidation(),
            ["d3.hierarchy"] = ReviewD3Hierarchy.Observe(),
            ["d3.force"] = ReviewD3Force.Observe()
            ,["d3.generators"] = ReviewD3Generators.Observe()
            ,["d3.types"] = ReviewD3Types.Observe()
            ,["chart.descriptors"] = ReviewChartDescriptors.Observe()
            ,["chart.surface"] = ReviewChartSurface.Observe()
            ,["chart.accessibility"] = ReviewChartAccessibility.Observe()
            ,["chart.helpers"] = ReviewChartHelpers.Observe()
            ,["chart.handles"] = ReviewChartHandles.Observe()
            ,["data.grid"] = ReviewDataGrid.Observe()
            ,["review.docking.declarations"] = ReviewDockingDeclarations.Observe()
            ,["review.chart.elements"] = ReviewChartElementDeclarations.Observe()
            ,["review.win2d.declarations"] = ReviewWin2DDeclarations.Observe()
            ,["review.markdown.declarations"] = ReviewMarkdownDeclarations.Observe()
            ,["review.docking.persistence"] = ReviewDockingPersistenceDeclarations.Observe()
            ,["review.context.document"] = ReviewContextAndDocumentDeclarations.Observe()
            ,["review.docking.events"] = ReviewDockingEventDeclarations.Observe()
            ,["review.docking.infrastructure"] = ReviewDockingInfrastructureDeclarations.Observe()
            ,["review.advanced.interfaces"] = ReviewAdvancedInterfaces.Observe()
            ,["review.advanced.factories"] = ReviewAdvancedFactories.Observe()
            ,["review.advanced.hooks"] = ReviewAdvancedHooks.Observe()
            ,["review.reference.builders"] = ReviewReferenceBuilders.Observe()
            ,["review.enum.special"] = ReviewSpecialEnums.Observe()
            ,["review.chart.series"] = ReviewChartSeriesDescriptor.Observe()
            ,["review.docking.event.modifiers"] = ReviewDockingEventModifiers.Observe()
            ,["review.accessibility.records"] = ReviewAccessibilityRecords.Observe()
            ,["review.animation.declarations"] = ReviewAnimationDeclarations.Observe()
            ,["review.applied.property"] = ReviewAppliedProperty.Observe()
            ,["review.diagnostic.records"] = ReviewDiagnosticRecords.Observe()
            ,["review.accessibility.scanner"] = ReviewAccessibilityScanner.Observe()
            ,["review.transition.records"] = ReviewTransitionRecords.Observe()
            ,["review.connected.transition"] = ReviewConnectedTransition.Observe()
            ,["review.flex.panel"] = ReviewFlexPanel.Observe()
            ,["review.standard.command"] = ReviewStandardCommand.Observe()
            ,["review.relative.panel.attached"] = ReviewRelativePanelAttached.Observe()
            ,["review.picker.option.records"] = ReviewPickerOptionRecords.Observe()
            ,["review.element.extras"] = ReviewElementExtras.Observe()
            ,["review.jump.list.item"] = ReviewJumpListItem.Observe()
            ,["review.devtools.cli.options"] = ReviewDevtoolsCliOptions.Observe()
            ,["review.rich.text.paragraph"] = ReviewRichTextParagraph.Observe()
            ,["review.flex.attached"] = ReviewFlexAttached.Observe()
            ,["review.menu.flyout.item.data"] = ReviewMenuFlyoutItemData.Observe()
            ,["review.app.bar.button.data"] = ReviewAppBarButtonData.Observe()
            ,["review.command.records"] = ReviewCommandRecords.Observe()
            ,["review.popup.dialog.records"] = ReviewPopupDialogRecords.Observe()
            ,["review.tab.view.item.data"] = ReviewTabViewItemData.Observe()
            ,["review.devtools.boot.request"] = ReviewDevtoolsBootRequest.Observe()
            ,["review.masked.text.box"] = ReviewMaskedTextBox.Observe()
            ,["review.property.grid.element"] = ReviewPropertyGridElement.Observe()
            ,["review.grid.size"] = ReviewGridSize.Observe()
            ,["review.flex.element"] = ReviewFlexElement.Observe()
            ,["review.element.modifiers.surface"] = ReviewElementModifiersSurface.Observe()
            ,["review.element.extensions.surface"] = ReviewElementExtensionsSurface.Observe()
            ,["review.validation.context"] = ReviewValidationContext.Observe()
            ,["review.drag.data"] = ReviewDragData.Observe()
            ,["review.reactor.window"] = ReviewReactorWindow.Observe()
            ,["review.reconciler"] = ReviewReconciler.Observe()
            ,["review.reactor.app"] = ReviewReactorApp.Observe()
            ,["review.control.descriptor"] = ReviewControlDescriptor.Observe()
            ,["review.templated.tree.view"] = ReviewTemplatedTreeViewElement.Observe()
            ,["review.templated.collections"] = ReviewTemplatedCollections.Observe()
            ,["review.collection.bases"] = ReviewCollectionBases.Observe()
            ,["review.reactor.binding"] = ReviewReactorBinding.Observe()
            ,["review.editors"] = ReviewEditors.Observe()
            ,["review.window.spec"] = ReviewWindowSpec.Observe()
            ,["review.reactor.hosts"] = ReviewReactorHosts.Observe()
            ,["review.render.context"] = ReviewRenderContext.Observe()
            ,["review.element.surface"] = ReviewElementSurface.Observe()
            ,["review.lazy.stacks"] = ReviewLazyStacks.Observe()
            ,["review.templated.tree.base"] = ReviewTemplatedTreeViewBase.Observe()
            ,["review.auto.suggest"] = ReviewAutoSuggest.Observe()
            ,["review.query.cache"] = ReviewQueryCache.Observe()
            ,["review.navigation.handle"] = ReviewNavigationHandle.Observe()
            ,["review.reactor.event"] = ReviewReactorEvent.Observe()
            ,["review.interaction.state.values"] = ReviewInteractionStateValues.Observe()
            ,["review.image.element"] = ReviewImageElement.Observe()
            ,["review.popup.element"] = ReviewPopupElement.Observe()
            ,["review.lazy.stack.base"] = ReviewLazyStackBase.Observe()
            ,["review.reactor.tray.icon"] = ReviewReactorTrayIcon.Observe()
            ,["review.pan.gesture.config"] = ReviewPanGestureConfig.Observe()
            ,["preview19.descriptor.names"] = ReviewPreview19Remaining.DescriptorNames()
            ,["preview19.chart.background"] = ReviewPreview19Remaining.ChartBackground()
            ,["preview19.flyout.set"] = ReviewPreview19Remaining.FlyoutSet()
            ,["review.diagnostic.value"] = ReviewRemainingSurfaces.Observe("diagnostic-value", "DiagnosticValue")
            ,["review.folder.picker.options"] = ReviewRemainingSurfaces.Observe("folder-picker-options", "FolderPickerOptions")
            ,["review.form.field.element"] = ReviewRemainingSurfaces.Observe("form-field-element", "FormFieldElement")
            ,["review.keyed.list.diagnostic"] = ReviewRemainingSurfaces.Observe("keyed-list-diagnostic", "KeyedListDiagnostic")
            ,["review.input.formatter"] = ReviewRemainingSurfaces.Observe("input-formatter", "InputFormatter")
            ,["review.media.player.element"] = ReviewRemainingSurfaces.Observe("media-player-element", "MediaPlayerElementElement")
            ,["review.pan.gesture"] = ReviewRemainingSurfaces.Observe("pan-gesture", "PanGesture")
            ,["review.radio.menu.flyout.item.data"] = ReviewRemainingSurfaces.Observe("radio-menu-flyout-item-data", "RadioMenuFlyoutItemData")
            ,["review.reference.edge.snapshot"] = ReviewRemainingSurfaces.Observe("reference-edge-snapshot", "ReferenceEdgeSnapshot")
            ,["review.rich.text.hyperlink"] = ReviewRemainingSurfaces.Observe("rich-text-hyperlink", "RichTextHyperlink")
            ,["review.rich.text.inline"] = ReviewRemainingSurfaces.Observe("rich-text-inline", "RichTextInline")
            ,["review.parallax.view.element"] = ReviewRemainingSurfaces.Observe("parallax-view-element", "ParallaxViewElement")
            ,["review.virtual.list.element"] = ReviewRemainingSurfaces.Observe("virtual-list-element", "VirtualListElement")
            ,["review.validation.visualizer.element"] = ReviewRemainingSurfaces.Observe("validation-visualizer-element", "ValidationVisualizerElement")
            ,["review.thumbnail.toolbar.button"] = ReviewRemainingSurfaces.Observe("thumbnail-toolbar-button", "ThumbnailToolbarButton")
            ,["review.semantic.description"] = ReviewRemainingSurfaces.Observe("semantic-description", "SemanticDescription")
            ,["review.app.bar.toggle.button.data"] = ReviewRemainingSurfaces.Observe("app-bar-toggle-button-data", "AppBarToggleButtonData")
            ,["review.swipe.item.data"] = ReviewRemainingSurfaces.Observe("swipe-item-data", "SwipeItemData")
            ,["review.validation.rule.element"] = ReviewRemainingSurfaces.Observe("validation-rule-element", "ValidationRuleElement")
            ,["review.intl.accessor"] = ReviewRemainingSurfaces.Observe("intl-accessor", "IntlAccessor")
            ,["review.toggle.menu.flyout.item.data"] = ReviewRemainingSurfaces.Observe("toggle-menu-flyout-item-data", "ToggleMenuFlyoutItemData")
            ,["review.drop.target.config"] = ReviewRemainingSurfaces.Observe("drop-target-config", "DropTargetConfig")
            ,["review.data.request"] = ReviewRemainingSurfaces.Observe("data-request", "DataRequest")
            ,["review.keyframe.def"] = ReviewRemainingSurfaces.Observe("keyframe-def", "KeyframeDef")
            ,["review.navigation.view.element"] = ReviewRemainingSurfaces.Observe("navigation-view-element", "NavigationViewElement")
            ,["review.swipe.control.element"] = ReviewRemainingSurfaces.Observe("swipe-control-element", "SwipeControlElement")
            ,["review.command.bar.flyout.element"] = ReviewRemainingSurfaces.Observe("command-bar-flyout-element", "CommandBarFlyoutElement")
            ,["review.command.bar.element"] = ReviewRemainingSurfaces.Observe("command-bar-element", "CommandBarElement")
            ,["review.resource.builder"] = ReviewRemainingSurfaces.Observe("resource-builder", "ResourceBuilder")
            ,["review.locale.provider.element"] = ReviewRemainingSurfaces.Observe("locale-provider-element", "LocaleProviderElement")
            ,["review.rich.text.run"] = ReviewRemainingSurfaces.Observe("rich-text-run", "RichTextRun")
            ,["review.resource.options"] = ReviewRemainingSurfaces.Observe("resource-options", "ResourceOptions")
            ,["review.navigation.host.element"] = ReviewRemainingSurfaces.Observe("navigation-host-element", "NavigationHostElement")
            ,["review.visual.modifiers"] = ReviewRemainingSurfaces.Observe("visual-modifiers", "VisualModifiers")
            ,["review.web.view2.element"] = ReviewRemainingSurfaces.Observe("web-view2-element", "WebView2Element")
            ,["review.navigation.view.item.data"] = ReviewRemainingSurfaces.Observe("navigation-view-item-data", "NavigationViewItemData")
            ,["review.announce.handle"] = ReviewRemainingSurfaces.Observe("announce-handle", "AnnounceHandle")
            ,["review.application.persisted.scope"] = ReviewRemainingSurfaces.Observe("application-persisted-scope", "ApplicationPersistedScope")
            ,["review.cache.diagnostic.event"] = ReviewRemainingSurfaces.Observe("cache-diagnostic-event", "CacheDiagnosticEvent")
            ,["review.column.pin.attribute"] = ReviewRemainingSurfaces.Observe("column-pin-attribute", "ColumnPinAttribute")
            ,["review.column.width.attribute"] = ReviewRemainingSurfaces.Observe("column-width-attribute", "ColumnWidthAttribute")
            ,["review.date.format.options"] = ReviewRemainingSurfaces.Observe("date-format-options", "DateFormatOptions")
            ,["review.deep.link.diagnostic.event"] = ReviewRemainingSurfaces.Observe("deep-link-diagnostic-event", "DeepLinkDiagnosticEvent")
            ,["review.drag.target.args"] = ReviewRemainingSurfaces.Observe("drag-target-args", "DragTargetArgs")
            ,["review.drag.ui.override.handle"] = ReviewRemainingSurfaces.Observe("drag-ui-override-handle", "DragUIOverrideHandle")
            ,["review.element.pool"] = ReviewRemainingSurfaces.Observe("element-pool", "ElementPool")
            ,["review.element.ref"] = ReviewRemainingSurfaces.Observe("element-ref", "ElementRef")
            ,["review.focus.revalidation.service"] = ReviewRemainingSurfaces.Observe("focus-revalidation-service", "FocusRevalidationService")
            ,["review.focus.trap.handle"] = ReviewRemainingSurfaces.Observe("focus-trap-handle", "FocusTrapHandle")
            ,["review.formatter.pipeline"] = ReviewRemainingSurfaces.Observe("formatter-pipeline", "FormatterPipeline")
            ,["review.hook.order.exception"] = ReviewRemainingSurfaces.Observe("hook-order-exception", "HookOrderException")
            ,["review.interaction.states.builder"] = ReviewRemainingSurfaces.Observe("interaction-states-builder", "InteractionStatesBuilder")
            ,["review.json.file.store"] = ReviewRemainingSurfaces.Observe("json-file-store", "JsonFileStore")
            ,["review.keyframe.builder"] = ReviewRemainingSurfaces.Observe("keyframe-builder", "KeyframeBuilder")
            ,["review.mask.engine"] = ReviewRemainingSurfaces.Observe("mask-engine", "MaskEngine")
            ,["review.message.cache"] = ReviewRemainingSurfaces.Observe("message-cache", "MessageCache")
            ,["review.property.editor.attribute"] = ReviewRemainingSurfaces.Observe("property-editor-attribute", "PropertyEditorAttribute")
            ,["review.property.grid.component"] = ReviewRemainingSurfaces.Observe("property-grid-component", "PropertyGridComponent")
            ,["review.property.hidden.attribute"] = ReviewRemainingSurfaces.Observe("property-hidden-attribute", "PropertyHiddenAttribute")
            ,["review.property.order.attribute"] = ReviewRemainingSurfaces.Observe("property-order-attribute", "PropertyOrderAttribute")
            ,["review.property.read.only.attribute"] = ReviewRemainingSurfaces.Observe("property-read-only-attribute", "PropertyReadOnlyAttribute")
            ,["review.reactor.app.context"] = ReviewRemainingSurfaces.Observe("reactor-app-context", "ReactorAppContext")
            ,["review.reactor.application"] = ReviewRemainingSurfaces.Observe("reactor-application", "ReactorApplication")
            ,["review.reactor.host.info"] = ReviewRemainingSurfaces.Observe("reactor-host-info", "ReactorHostInfo")
            ,["review.reactor.source.transparent.attribute"] = ReviewRemainingSurfaces.Observe("reactor-source-transparent-attribute", "ReactorSourceTransparentAttribute")
            ,["review.render.error"] = ReviewRemainingSurfaces.Observe("render-error", "RenderError")
            ,["review.resw.resource.provider"] = ReviewRemainingSurfaces.Observe("resw-resource-provider", "ReswResourceProvider")
            ,["review.route.args"] = ReviewRemainingSurfaces.Observe("route-args", "RouteArgs")
            ,["review.scroll.animation.builder"] = ReviewRemainingSurfaces.Observe("scroll-animation-builder", "ScrollAnimationBuilder")
            ,["review.semantic.panel"] = ReviewRemainingSurfaces.Observe("semantic-panel", "SemanticPanel")
            ,["review.semantic.panel.automation.peer"] = ReviewRemainingSurfaces.Observe("semantic-panel-automation-peer", "SemanticPanelAutomationPeer")
            ,["review.taskbar.item"] = ReviewRemainingSurfaces.Observe("taskbar-item", "TaskbarItem")
            ,["review.taskbar.overlay"] = ReviewRemainingSurfaces.Observe("taskbar-overlay", "TaskbarOverlay")
            ,["review.taskbar.progress"] = ReviewRemainingSurfaces.Observe("taskbar-progress", "TaskbarProgress")
            ,["review.transition.diagnostic.event"] = ReviewRemainingSurfaces.Observe("transition-diagnostic-event", "TransitionDiagnosticEvent")
            ,["review.type.registry"] = ReviewRemainingSurfaces.Observe("type-registry", "TypeRegistry")
        };
        File.WriteAllText(path, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        ReviewMetadata.Write(Path.ChangeExtension(path, ".metadata.json"));
        ReviewElementModifiers.Write(Path.ChangeExtension(path, ".modifiers.json"));
        ReviewSpecificModifiers.Write(Path.ChangeExtension(path, ".specific-modifiers.json"));
        ReviewRecordProperties.Write(Path.ChangeExtension(path, ".record-properties.json"));
        ReviewEnums.Write(Path.ChangeExtension(path, ".enums.json"));
    }

    private static string Attempt(Func<string> action)
    {
        try { return action(); }
        catch (ArgumentException ex) { return ex.GetType().Name + ":" + ex.ParamName; }
        catch (Exception ex) { return ex.GetType().Name; }
    }

    private static string[] Persistence()
    {
        var results = new List<string>
        {
            Attempt(() => { using var scope = new WindowPersistedScope(0); return "created"; }),
            Attempt(() => { using var scope = new ApplicationPersistedScope(-1); return "created"; })
        };
        using var window = new WindowPersistedScope(2);
        window.Set("a", 1);
        window.Set("b", 2);
        results.Add($"wrong-type:{window.TryGet<string>("a", out _)}");
        window.Set("c", 3);
        results.Add($"evicted:{window.TryGet<int>("b", out _)}:{window.TryGet<int>("a", out _)}:{window.Count}");
        window.Set<string?>("null", null);
        results.Add($"null:{window.TryGet<string?>("null", out _)}");
        results.Add(Attempt(() => { window.Set(" ", 1); return "stored"; }));
        results.Add(Attempt(() => { window.Remove(new string('x', 257)); return "removed"; }));
        window.Dispose();
        results.Add(Attempt(() => { window.Set(" ", 1); return $"disposed:{window.Count}"; }));

        using var app = new ApplicationPersistedScope(4);
        for (int i = 0; i < 4; i++) app.Set("k" + i, i);
        app.TryGet<int>("k0", out _);
        results.Add($"trim:{app.Trim(2)}:{app.Count}:{app.TryGet<int>("k0", out _)}");
        results.Add($"pressure:{app.ApplyMemoryPressureTrim()}:{app.Count}");
        app.Dispose();
        results.Add($"disposed:{app.Trim(0)}:{app.ApplyMemoryPressureTrim()}:{app.Count}");
        return results.ToArray();
    }

    private static string[] SearchArguments() =>
    [
        Attempt(() => { using var search = new SearchApi.SearchManager<int>(null!, 1); return "created"; }),
        Attempt(() =>
        {
            using var search = new SearchApi.SearchManager<int>((_, _) => Task.FromResult<IReadOnlyList<int>>([]), -2);
            search.Search("query");
            return "scheduled";
        }),
        Attempt(() =>
        {
            using var search = new SearchApi.SearchManager<int>((_, _) => Task.FromResult<IReadOnlyList<int>>([]), 1);
            search.Search(null!);
            return search.State.ToString();
        })
    ];

    private static string[] LinearScaleCases()
    {
        var results = new List<string>();
        static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        foreach (var (domain, range) in new[]
        {
            (new[] { 0d, 4d }, new[] { 8d, 0d }),
            (new[] { 4d, 0d }, new[] { -2d, 6d }),
            (new[] { 2d, 2d }, new[] { 1d, 9d })
        })
        {
            var scale = new LinearScale(domain, range);
            var copy = scale.Copy().SetClamp(true).SetUnknown(-7);
            results.Add(string.Join("/", new[]
            {
                scale.Map(-2), scale.Map(2), scale.Invert(4), copy.Map(-2),
                copy.Invert(15), copy.Map(double.NaN), scale.Map(9)
            }.Select(Number)));
        }
        return results.ToArray();
    }
}
