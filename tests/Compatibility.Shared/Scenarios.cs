using System.Text.Json;

namespace Compatibility;

internal interface IDriver
{
    object Input(int index);
    string Read(int index);
    void Write(int index, string text);
    void Click(int index);
    Task SettleAsync();
}

internal static class Scenarios
{
    public static async Task<string> RunAsync(IDriver ui)
    {
        await ui.SettleAsync();
        await SharedFitParent.ObserveAsync(ui, 0);
        var first = ui.Input(0);
        var second = ui.Input(1);
        var omitted = TextBox().Value;
        var empty = TextBox("").Value;
        var original = Button(label: "identity");
        ButtonElement keyed = original.WithKey(key: "a");
        var same = keyed.WithKey("a");
        var changed = ElementExtensions.WithKey(el: keyed, key: "b");
        var states = new List<string>();
        var identity = new List<string>();

        void Capture()
        {
            states.Add(ui.Read(0));
            states.Add(ui.Read(1));
            identity.Add(ReferenceEquals(first, ui.Input(0)) && ReferenceEquals(second, ui.Input(1))
                ? "retained" : "replaced");
        }

        Capture();
        SharedControls.Edit();
        ui.Write(0, "abc");
        await ui.SettleAsync();
        ui.Write(1, "edited");
        await ui.SettleAsync();
        Capture();
        ui.Click(0); // first retains user input, second becomes explicitly empty
        await ui.SettleAsync();
        await SharedFitParent.ObserveAsync(ui, 1);
        SharedControls.Capture();
        Capture();
        ui.Write(0, "中文");
        await ui.SettleAsync();
        ui.Click(0); // release second to the native control
        await ui.SettleAsync();
        await SharedFitParent.ObserveAsync(ui, 2);
        SharedControls.Capture();
        SharedControls.Edit();
        ui.Write(1, "local");
        await ui.SettleAsync();
        Capture();
        ui.Click(0); // take control again
        await ui.SettleAsync();
        SharedControls.Capture();
        Capture();

        // The first button is still Next, the second belongs to Family.
        // Click a, swap [a,b] to [b,a], click a in its new position, then b.
        // Change b's props and remove a, then remount a with fresh state.
        foreach (int button in new[] { 2, 1, 3, 2, 1, 1, 3 })
        {
            ui.Click(button);
            await ui.SettleAsync();
        }

        var routes = SharedNavigation.Exercise();
        await ui.SettleAsync();
        IndependentReviewCases.WriteIfRequested();
        return JsonSerializer.Serialize(new Dictionary<string, string[]>
        {
            ["advanced.docking"] = AdvancedCases.Docking(),
            ["advanced.grid"] = await AdvancedCases.GridAsync(),
            ["advanced.scaling"] = AdvancedCases.Scaling(),
            ["advanced.markdown"] = AdvancedCases.RenderMarkdown(),
            ["input.formatting"] = AdvancedCases.Formatting(),
            ["preview19.calls"] = Preview19Calls.Run(),
            ["review.preview19.behavior"] = await Preview19BehaviorCases.ObserveAsync(),
            ["preview19.descriptor.names"] = ReviewPreview19Remaining.DescriptorNames(),
            ["preview19.chart.background"] = ReviewPreview19Remaining.ChartBackground(),
            ["preview19.flyout.set"] = ReviewPreview19Remaining.FlyoutSet(),
            ["review.d3.scales"] = ReviewScales.Observe(),
            ["review.d3.scale-families"] = ReviewScaleFamilies.Observe(),
            ["review.d3.ease"] = ReviewD3Math.Ease(),
            ["review.d3.statistics"] = ReviewD3Math.Statistics(),
            ["review.d3.bisect"] = ReviewD3Math.Bisect(),
            ["review.d3.colors"] = ReviewD3ColorFormat.Colors(),
            ["review.d3.format"] = ReviewD3ColorFormat.Format(),
            ["review.d3.arrays"] = ReviewD3Arrays.Arrays(),
            ["review.d3.geometry-interpolation"] = ReviewD3Arrays.GeometryAndInterpolation(),
            ["review.d3.random"] = ReviewD3Random.Observe(),
            ["review.d3.hierarchy"] = ReviewD3Hierarchy.Observe(),
            ["review.d3.force"] = ReviewD3Force.Observe(),
            ["review.d3.generators"] = ReviewD3Generators.Observe(),
            ["review.d3.types"] = ReviewD3Types.Observe(),
            ["review.chart.descriptors"] = ReviewChartDescriptors.Observe(),
            ["review.chart.surface"] = ReviewChartSurface.Observe(),
            ["review.chart.accessibility"] = ReviewChartAccessibility.Observe(),
            ["review.chart.helpers"] = ReviewChartHelpers.Observe(),
            ["review.chart.handles"] = ReviewChartHandles.Observe(),
            ["data.grid"] = ReviewDataGrid.Observe(),
            ["review.docking.declarations"] = ReviewDockingDeclarations.Observe(),
            ["review.chart.elements"] = ReviewChartElementDeclarations.Observe(),
            ["review.win2d.declarations"] = ReviewWin2DDeclarations.Observe(),
            ["review.markdown.declarations"] = ReviewMarkdownDeclarations.Observe(),
            ["review.docking.persistence"] = ReviewDockingPersistenceDeclarations.Observe(),
            ["review.context.document"] = ReviewContextAndDocumentDeclarations.Observe(),
            ["review.docking.events"] = ReviewDockingEventDeclarations.Observe(),
            ["review.docking.infrastructure"] = ReviewDockingInfrastructureDeclarations.Observe(),
            ["review.advanced.interfaces"] = ReviewAdvancedInterfaces.Observe(),
            ["review.advanced.factories"] = ReviewAdvancedFactories.Observe(),
            ["review.advanced.hooks"] = ReviewAdvancedHooks.Observe(),
            ["review.reference.builders"] = ReviewReferenceBuilders.Observe(),
            ["review.enum.special"] = ReviewSpecialEnums.Observe(),
            ["review.chart.series"] = ReviewChartSeriesDescriptor.Observe(),
            ["review.docking.event.modifiers"] = ReviewDockingEventModifiers.Observe(),
            ["review.accessibility.records"] = ReviewAccessibilityRecords.Observe(),
            ["review.animation.declarations"] = ReviewAnimationDeclarations.Observe(),
            ["review.applied.property"] = ReviewAppliedProperty.Observe(),
            ["review.diagnostic.records"] = ReviewDiagnosticRecords.Observe(),
            ["review.accessibility.scanner"] = ReviewAccessibilityScanner.Observe(),
            ["review.transition.records"] = ReviewTransitionRecords.Observe(),
            ["review.connected.transition"] = ReviewConnectedTransition.Observe(),
            ["review.flex.panel"] = ReviewFlexPanel.Observe(),
            ["review.standard.command"] = ReviewStandardCommand.Observe(),
            ["review.relative.panel.attached"] = ReviewRelativePanelAttached.Observe(),
            ["review.picker.option.records"] = ReviewPickerOptionRecords.Observe(),
            ["review.element.extras"] = ReviewElementExtras.Observe(),
            ["review.jump.list.item"] = ReviewJumpListItem.Observe(),
            ["review.devtools.cli.options"] = ReviewDevtoolsCliOptions.Observe(),
            ["review.rich.text.paragraph"] = ReviewRichTextParagraph.Observe(),
            ["review.flex.attached"] = ReviewFlexAttached.Observe(),
            ["review.menu.flyout.item.data"] = ReviewMenuFlyoutItemData.Observe(),
            ["review.app.bar.button.data"] = ReviewAppBarButtonData.Observe(),
            ["review.command.records"] = ReviewCommandRecords.Observe(),
            ["review.popup.dialog.records"] = ReviewPopupDialogRecords.Observe(),
            ["review.tab.view.item.data"] = ReviewTabViewItemData.Observe(),
            ["review.devtools.boot.request"] = ReviewDevtoolsBootRequest.Observe(),
            ["review.masked.text.box"] = ReviewMaskedTextBox.Observe(),
            ["review.property.grid.element"] = ReviewPropertyGridElement.Observe(),
            ["review.grid.size"] = ReviewGridSize.Observe(),
            ["review.flex.element"] = ReviewFlexElement.Observe(),
            ["review.element.modifiers.surface"] = ReviewElementModifiersSurface.Observe(),
            ["review.element.extensions.surface"] = ReviewElementExtensionsSurface.Observe(),
            ["review.validation.context"] = ReviewValidationContext.Observe(),
            ["review.drag.data"] = ReviewDragData.Observe(),
            ["review.reactor.window"] = ReviewReactorWindow.Observe(),
            ["review.reconciler"] = ReviewReconciler.Observe(),
            ["review.reactor.app"] = ReviewReactorApp.Observe(),
            ["review.control.descriptor"] = ReviewControlDescriptor.Observe(),
            ["review.templated.tree.view"] = ReviewTemplatedTreeViewElement.Observe(),
            ["review.templated.collections"] = ReviewTemplatedCollections.Observe(),
            ["review.collection.bases"] = ReviewCollectionBases.Observe(),
            ["review.reactor.binding"] = ReviewReactorBinding.Observe(),
            ["review.editors"] = ReviewEditors.Observe(),
            ["review.window.spec"] = ReviewWindowSpec.Observe(),
            ["review.reactor.hosts"] = ReviewReactorHosts.Observe(),
            ["review.render.context"] = ReviewRenderContext.Observe(),
            ["review.element.surface"] = ReviewElementSurface.Observe(),
            ["review.lazy.stacks"] = ReviewLazyStacks.Observe(),
            ["review.templated.tree.base"] = ReviewTemplatedTreeViewBase.Observe(),
            ["review.auto.suggest"] = ReviewAutoSuggest.Observe(),
            ["review.query.cache"] = ReviewQueryCache.Observe(),
            ["review.navigation.handle"] = ReviewNavigationHandle.Observe(),
            ["review.reactor.event"] = ReviewReactorEvent.Observe(),
            ["review.interaction.state.values"] = ReviewInteractionStateValues.Observe(),
            ["review.image.element"] = ReviewImageElement.Observe(),
            ["review.popup.element"] = ReviewPopupElement.Observe(),
            ["review.lazy.stack.base"] = ReviewLazyStackBase.Observe(),
            ["review.reactor.tray.icon"] = ReviewReactorTrayIcon.Observe(),
            ["review.pan.gesture.config"] = ReviewPanGestureConfig.Observe(),
            ["review.diagnostic.value"] = ReviewRemainingSurfaces.Observe("diagnostic-value", "DiagnosticValue"),
            ["review.folder.picker.options"] = ReviewRemainingSurfaces.Observe("folder-picker-options", "FolderPickerOptions"),
            ["review.form.field.element"] = ReviewRemainingSurfaces.Observe("form-field-element", "FormFieldElement"),
            ["review.keyed.list.diagnostic"] = ReviewRemainingSurfaces.Observe("keyed-list-diagnostic", "KeyedListDiagnostic"),
            ["review.input.formatter"] = ReviewRemainingSurfaces.Observe("input-formatter", "InputFormatter"),
            ["review.media.player.element"] = ReviewRemainingSurfaces.Observe("media-player-element", "MediaPlayerElementElement"),
            ["review.pan.gesture"] = ReviewRemainingSurfaces.Observe("pan-gesture", "PanGesture"),
            ["review.radio.menu.flyout.item.data"] = ReviewRemainingSurfaces.Observe("radio-menu-flyout-item-data", "RadioMenuFlyoutItemData"),
            ["review.reference.edge.snapshot"] = ReviewRemainingSurfaces.Observe("reference-edge-snapshot", "ReferenceEdgeSnapshot"),
            ["review.rich.text.hyperlink"] = ReviewRemainingSurfaces.Observe("rich-text-hyperlink", "RichTextHyperlink"),
            ["review.rich.text.inline"] = ReviewRemainingSurfaces.Observe("rich-text-inline", "RichTextInline"),
            ["review.parallax.view.element"] = ReviewRemainingSurfaces.Observe("parallax-view-element", "ParallaxViewElement"),
            ["review.virtual.list.element"] = ReviewRemainingSurfaces.Observe("virtual-list-element", "VirtualListElement"),
            ["review.validation.visualizer.element"] = ReviewRemainingSurfaces.Observe("validation-visualizer-element", "ValidationVisualizerElement"),
            ["review.thumbnail.toolbar.button"] = ReviewRemainingSurfaces.Observe("thumbnail-toolbar-button", "ThumbnailToolbarButton"),
            ["review.semantic.description"] = ReviewRemainingSurfaces.Observe("semantic-description", "SemanticDescription"),
            ["review.app.bar.toggle.button.data"] = ReviewRemainingSurfaces.Observe("app-bar-toggle-button-data", "AppBarToggleButtonData"),
            ["review.swipe.item.data"] = ReviewRemainingSurfaces.Observe("swipe-item-data", "SwipeItemData"),
            ["review.validation.rule.element"] = ReviewRemainingSurfaces.Observe("validation-rule-element", "ValidationRuleElement"),
            ["review.intl.accessor"] = ReviewRemainingSurfaces.Observe("intl-accessor", "IntlAccessor"),
            ["review.toggle.menu.flyout.item.data"] = ReviewRemainingSurfaces.Observe("toggle-menu-flyout-item-data", "ToggleMenuFlyoutItemData"),
            ["review.drop.target.config"] = ReviewRemainingSurfaces.Observe("drop-target-config", "DropTargetConfig"),
            ["review.data.request"] = ReviewRemainingSurfaces.Observe("data-request", "DataRequest"),
            ["review.keyframe.def"] = ReviewRemainingSurfaces.Observe("keyframe-def", "KeyframeDef"),
            ["review.navigation.view.element"] = ReviewRemainingSurfaces.Observe("navigation-view-element", "NavigationViewElement"),
            ["review.swipe.control.element"] = ReviewRemainingSurfaces.Observe("swipe-control-element", "SwipeControlElement"),
            ["review.command.bar.flyout.element"] = ReviewRemainingSurfaces.Observe("command-bar-flyout-element", "CommandBarFlyoutElement"),
            ["review.command.bar.element"] = ReviewRemainingSurfaces.Observe("command-bar-element", "CommandBarElement"),
            ["review.resource.builder"] = ReviewRemainingSurfaces.Observe("resource-builder", "ResourceBuilder"),
            ["review.locale.provider.element"] = ReviewRemainingSurfaces.Observe("locale-provider-element", "LocaleProviderElement"),
            ["review.rich.text.run"] = ReviewRemainingSurfaces.Observe("rich-text-run", "RichTextRun"),
            ["review.resource.options"] = ReviewRemainingSurfaces.Observe("resource-options", "ResourceOptions"),
            ["review.navigation.host.element"] = ReviewRemainingSurfaces.Observe("navigation-host-element", "NavigationHostElement"),
            ["review.visual.modifiers"] = ReviewRemainingSurfaces.Observe("visual-modifiers", "VisualModifiers"),
            ["review.web.view2.element"] = ReviewRemainingSurfaces.Observe("web-view2-element", "WebView2Element"),
            ["review.navigation.view.item.data"] = ReviewRemainingSurfaces.Observe("navigation-view-item-data", "NavigationViewItemData"),
            ["review.announce.handle"] = ReviewRemainingSurfaces.Observe("announce-handle", "AnnounceHandle"),
            ["review.application.persisted.scope"] = ReviewRemainingSurfaces.Observe("application-persisted-scope", "ApplicationPersistedScope"),
            ["review.cache.diagnostic.event"] = ReviewRemainingSurfaces.Observe("cache-diagnostic-event", "CacheDiagnosticEvent"),
            ["review.column.pin.attribute"] = ReviewRemainingSurfaces.Observe("column-pin-attribute", "ColumnPinAttribute"),
            ["review.column.width.attribute"] = ReviewRemainingSurfaces.Observe("column-width-attribute", "ColumnWidthAttribute"),
            ["review.date.format.options"] = ReviewRemainingSurfaces.Observe("date-format-options", "DateFormatOptions"),
            ["review.deep.link.diagnostic.event"] = ReviewRemainingSurfaces.Observe("deep-link-diagnostic-event", "DeepLinkDiagnosticEvent"),
            ["review.drag.target.args"] = ReviewRemainingSurfaces.Observe("drag-target-args", "DragTargetArgs"),
            ["review.drag.ui.override.handle"] = ReviewRemainingSurfaces.Observe("drag-ui-override-handle", "DragUIOverrideHandle"),
            ["review.element.pool"] = ReviewRemainingSurfaces.Observe("element-pool", "ElementPool"),
            ["review.element.ref"] = ReviewRemainingSurfaces.Observe("element-ref", "ElementRef"),
            ["review.focus.revalidation.service"] = ReviewRemainingSurfaces.Observe("focus-revalidation-service", "FocusRevalidationService"),
            ["review.focus.trap.handle"] = ReviewRemainingSurfaces.Observe("focus-trap-handle", "FocusTrapHandle"),
            ["review.formatter.pipeline"] = ReviewRemainingSurfaces.Observe("formatter-pipeline", "FormatterPipeline"),
            ["review.hook.order.exception"] = ReviewRemainingSurfaces.Observe("hook-order-exception", "HookOrderException"),
            ["review.interaction.states.builder"] = ReviewRemainingSurfaces.Observe("interaction-states-builder", "InteractionStatesBuilder"),
            ["review.json.file.store"] = ReviewRemainingSurfaces.Observe("json-file-store", "JsonFileStore"),
            ["review.keyframe.builder"] = ReviewRemainingSurfaces.Observe("keyframe-builder", "KeyframeBuilder"),
            ["review.mask.engine"] = ReviewRemainingSurfaces.Observe("mask-engine", "MaskEngine"),
            ["review.message.cache"] = ReviewRemainingSurfaces.Observe("message-cache", "MessageCache"),
            ["review.property.editor.attribute"] = ReviewRemainingSurfaces.Observe("property-editor-attribute", "PropertyEditorAttribute"),
            ["review.property.grid.component"] = ReviewRemainingSurfaces.Observe("property-grid-component", "PropertyGridComponent"),
            ["review.property.hidden.attribute"] = ReviewRemainingSurfaces.Observe("property-hidden-attribute", "PropertyHiddenAttribute"),
            ["review.property.order.attribute"] = ReviewRemainingSurfaces.Observe("property-order-attribute", "PropertyOrderAttribute"),
            ["review.property.read.only.attribute"] = ReviewRemainingSurfaces.Observe("property-read-only-attribute", "PropertyReadOnlyAttribute"),
            ["review.reactor.app.context"] = ReviewRemainingSurfaces.Observe("reactor-app-context", "ReactorAppContext"),
            ["review.reactor.application"] = ReviewRemainingSurfaces.Observe("reactor-application", "ReactorApplication"),
            ["review.reactor.host.info"] = ReviewRemainingSurfaces.Observe("reactor-host-info", "ReactorHostInfo"),
            ["review.reactor.source.transparent.attribute"] = ReviewRemainingSurfaces.Observe("reactor-source-transparent-attribute", "ReactorSourceTransparentAttribute"),
            ["review.render.error"] = ReviewRemainingSurfaces.Observe("render-error", "RenderError"),
            ["review.resw.resource.provider"] = ReviewRemainingSurfaces.Observe("resw-resource-provider", "ReswResourceProvider"),
            ["review.route.args"] = ReviewRemainingSurfaces.Observe("route-args", "RouteArgs"),
            ["review.scroll.animation.builder"] = ReviewRemainingSurfaces.Observe("scroll-animation-builder", "ScrollAnimationBuilder"),
            ["review.semantic.panel"] = ReviewRemainingSurfaces.Observe("semantic-panel", "SemanticPanel"),
            ["review.semantic.panel.automation.peer"] = ReviewRemainingSurfaces.Observe("semantic-panel-automation-peer", "SemanticPanelAutomationPeer"),
            ["review.taskbar.item"] = ReviewRemainingSurfaces.Observe("taskbar-item", "TaskbarItem"),
            ["review.taskbar.overlay"] = ReviewRemainingSurfaces.Observe("taskbar-overlay", "TaskbarOverlay"),
            ["review.taskbar.progress"] = ReviewRemainingSurfaces.Observe("taskbar-progress", "TaskbarProgress"),
            ["review.transition.diagnostic.event"] = ReviewRemainingSurfaces.Observe("transition-diagnostic-event", "TransitionDiagnosticEvent"),
            ["review.type.registry"] = ReviewRemainingSurfaces.Observe("type-registry", "TypeRegistry"),
            ["review.data-contracts"] = await ReviewDataContracts.ObserveAsync(),
            ["review.command-interop"] = ReviewCommandInterop.Observe(),
            ["review.modifier-data"] = ReviewElementModifiers.Observe(),
            ["review.modifier-controls"] = ReviewSpecificModifiers.Observe(),
            ["review.record-properties"] = ReviewRecordProperties.Observe(),
            ["review.record-properties-002"] = ReviewRecordProperties.ObserveNext(),
            ["review.record-plain"] = ReviewRecordProperties.ObservePlain(),
            ["review.enums"] = ReviewEnums.Observe(ReviewEnumContracts.Signatures),
            ["navigation.stack"] = [.. routes, SharedNavigation.LastPage],
            ["dsl.named"] = [
                TextBlock(content: "body").Content, Heading(content: "title").Content,
                SubHeading(content: "section").Content, Caption(content: "note").Content,
                (original with { Label = "new" }).Label, original.Label
            ],
            ["input.optional"] = [omitted.HasValue ? "set" : "unset", empty.HasValue ? empty.Value : "unset"],
            ["input.values"] = states.ToArray(),
            ["input.identity"] = identity.ToArray(),
            ["input.callbacks"] = InputCase.Events.ToArray(),
            ["controls.ownership"] = SharedControls.Values.ToArray(),
            ["controls.events"] = SharedControls.Events.ToArray(),
            ["runtime.modifiers"] = RuntimeCases.MergeModifiers(),
            ["runtime.attached"] = RuntimeCases.AttachedState(),
            ["runtime.controls"] = RuntimeCases.ControlState(),
            ["state.persistence"] = SharedServices.Persistence(),
            ["state.descriptors"] = SharedServices.Descriptors(),
            ["state.search"] = await SharedServices.SearchAsync(),
            ["runtime.drag"] = await RuntimeCases.DragFormats(),
            ["layout.fitparent"] = await SharedFitParent.FinishAsync(ui),
            ["layout.fluent"] = SharedControls.Layout(),
            ["theme.resources"] = SharedControls.ThemeResources(),
            ["hooks.effects"] = InputCase.Effects.ToArray(),
            ["component.lifecycle"] = Family.Log.ToArray(),
            ["key.immutable"] = [
                original.Key ?? "unset", keyed.Key ?? "unset", changed.Key ?? "unset",
                ReferenceEquals(same, keyed) ? "retained" : "replaced",
                ReferenceEquals(changed, keyed) ? "retained" : "replaced"
            ]
        });
    }
}
