using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using FrameShift.Core.Actions;
using FrameShift.Core.AI.Upscale;
using FrameShift.Windows.Helpers;

namespace FrameShift.Windows.AI;

/// <summary>
/// Compact model + scale picker shown before the Upscale Image action runs. Uses the standard
/// FrameShift styled dropdown for the model, plus a scale row (x2 / x3 / x4 / custom size). The
/// custom width/height fields keep the source aspect ratio locked (editing one updates the other).
/// </summary>
public class UpscaleImagePickerForm : Form
{
    private readonly ComboBox _modelSelector;
    private readonly Label _descriptionLabel;
    private string _selectedModelId;

    private readonly int _sourceWidth;
    private readonly int _sourceHeight;
    private readonly double _ratio;
    private readonly bool _allowCustom;
    private bool _updatingFields;
    private readonly bool _videoMode;

    private readonly RadioButton _scale2;
    private readonly RadioButton _scale3;
    private readonly RadioButton _scale4;
    private readonly RadioButton _scaleCustom;
    private readonly CheckBox? _cudaOption;
    private readonly TextBox _widthBox;
    private readonly TextBox _heightBox;

    public UpscaleImagePickerForm(
        string sourceLabel,
        int sourceWidth,
        int sourceHeight,
        bool allowCustomSize,
        string? initialModelId = null,
        bool videoMode = false)
    {
        _videoMode = videoMode;
        var models = videoMode ? UpscaleModelCatalog.GetVideoModels() : UpscaleModelCatalog.GetImageModels();
        var requestedInitial = UpscaleModelCatalog.GetById(initialModelId);
        var initial = requestedInitial is not null && models.Any(model => model.Id == requestedInitial.Id)
            ? requestedInitial
            : videoMode ? UpscaleModelCatalog.GetDefaultVideo() : UpscaleModelCatalog.GetDefault();
        _selectedModelId = initial.Id;

        _sourceWidth = sourceWidth;
        _sourceHeight = sourceHeight;
        _allowCustom = allowCustomSize && sourceWidth > 0 && sourceHeight > 0;
        _ratio = _allowCustom ? (double)sourceWidth / sourceHeight : 1d;

        SuspendLayout();
        FrameShiftWindowPolicy.Initialize(this, new Size(640, 500), new Size(400, 300));
        string actionTitle = videoMode ? L.Get("UpscaleImagePickerForm_Upscale_Video_a5fd36b8") : L.Get("UpscaleImagePickerForm_Upscale_Image_a28d14ef");
        string actionIcon = videoMode ? IconPaths.UpscaleVideoAiIcon : IconPaths.UpscaleImageAiIcon;
        FrameShiftWindowChrome.Apply(this, $"FrameShift - {actionTitle}", IconPaths.FrameShiftAiIcon, IconPaths.AppIcon);
        var header = FrameShiftUiFactory.CreateHeader($"FrameShift - {actionTitle}", L.Format("UpscaleImagePickerForm_Source_0_653ab450",sourceLabel),
            actionIcon, IconPaths.FrameShiftAiIcon, "AI");
        _modelSelector = new ComboBox { Name = "model", DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "DisplayName" };
        foreach (var model in models) _modelSelector.Items.Add(model);
        _descriptionLabel = FrameShiftUiFactory.CreateWrappingLabel("");
        _modelSelector.SelectedIndexChanged += (_, _) =>
        {
            if (_modelSelector.SelectedItem is UpscaleModelDefinition model) SelectModel(model.Id);
        };
        _modelSelector.SelectedItem = initial;
        var modelSection = FrameShiftUiFactory.CreateSection(L.Get("UpscaleImagePickerForm_Model_44c0cd42"), FrameShiftUiFactory.CreateVerticalStack(
            FrameShiftUiFactory.CreateFieldRow(L.Get("UpscaleImagePickerForm_Model_a53a5cc6"), _modelSelector), _descriptionLabel));
        _scale2 = CreateScaleRadio("2x");
        _scale3 = CreateScaleRadio("3x");
        _scale4 = CreateScaleRadio("4x");
        _scaleCustom = CreateScaleRadio(L.Get("UpscaleImagePickerForm_Custom_size_ea19e183"));
        _scale4.Checked = true;
        _scaleCustom.Enabled = _allowCustom;
        _widthBox = new TextBox { Name = "width", TextAlign = HorizontalAlignment.Right };
        _heightBox = new TextBox { Name = "height", TextAlign = HorizontalAlignment.Right };
        var scaleSection = FrameShiftUiFactory.CreateSection(L.Get("UpscaleImagePickerForm_Scale_935c8b30"), FrameShiftUiFactory.CreateVerticalStack(
            FrameShiftUiFactory.CreateChoiceRow(_scale2, _scale3, _scale4, _scaleCustom),
            FrameShiftUiFactory.CreateFieldRow(L.Get("UpscaleImagePickerForm_Width_fa63f448"), _widthBox, "px", 128),
            FrameShiftUiFactory.CreateFieldRow(L.Get("UpscaleImagePickerForm_Height_b88589ff"), _heightBox, "px", 128),
            FrameShiftUiFactory.CreateWrappingLabel(_allowCustom
                ? L.Format("UpscaleImagePickerForm_Aspect_locked_to_the_source_Maximum__231a4253",_sourceWidth * 4,_sourceHeight * 4)
                : L.Format("UpscaleImagePickerForm_Custom_size_needs_a_single_0_x2_x3_x_72071df1",(videoMode ? L.Get("UpscaleImagePickerForm_video_516f7651") : L.Get("UpscaleImagePickerForm_image_ad51d0c7"))))));
        if (videoMode)
            _cudaOption = new CheckBox { Name = "upscaleCuda", Text = L.Get("UpscaleVideoPickerForm_ExperimentalCuda"), AutoSize = true };
        _scale2.CheckedChanged += (_, _) => RefreshCustomEnabled();
        _scale3.CheckedChanged += (_, _) => RefreshCustomEnabled();
        _scale4.CheckedChanged += (_, _) => RefreshCustomEnabled();
        _scaleCustom.CheckedChanged += (_, _) => RefreshCustomEnabled();
        _widthBox.TextChanged += (_, _) => OnWidthTyped();
        _heightBox.TextChanged += (_, _) => OnHeightTyped();
        RefreshCustomEnabled();
        var cancelButton = FrameShiftUiFactory.CreateMeasuredActionButton(L.Get("UpscaleImagePickerForm_Cancel_998b9c48"), false);
        cancelButton.DialogResult = DialogResult.Cancel;
        var upscaleButton = FrameShiftUiFactory.CreateMeasuredActionButton(L.Get("UpscaleImagePickerForm_Upscale_17a396e6"), true);
        upscaleButton.DialogResult = DialogResult.OK;
        AcceptButton = upscaleButton;
        CancelButton = cancelButton;
        var status = FrameShiftUiFactory.CreateStatusMessage(videoMode
            ? L.Get("UpscaleImagePickerForm_The_upscaled_video_keeps_its_frame_r_c8990db8")
            : L.Get("UpscaleImagePickerForm_The_upscaled_image_is_saved_as_a_new_6002fd91"));
        var body = _cudaOption is null
            ? FrameShiftUiFactory.CreateVerticalStack(modelSection, scaleSection)
            : FrameShiftUiFactory.CreateVerticalStack(modelSection, scaleSection, _cudaOption);
        var root = FrameShiftDialogLayout.Create(header, body,
            FrameShiftDialogLayout.CreateActions(cancelButton, upscaleButton), status);
        Controls.Add(root);
        Load += (_, _) => FrameShiftDialogLayout.FitInitialHeight(this, root);
        ResumeLayout(true);
    }
    /// <summary>The chosen model id, or null when the dialog was cancelled.</summary>
    public string? SelectedModelId => DialogResult == DialogResult.OK ? _selectedModelId : null;
    internal bool PreferCuda => _cudaOption is { Enabled: true, Checked: true };

    /// <summary>Preset factor ("2", "3", "4") when a preset is chosen; null when custom size is chosen.</summary>
    public string? SelectedScale
    {
        get
        {
            if (_scale2.Checked) return "2";
            if (_scale3.Checked) return "3";
            if (_scale4.Checked) return "4";
            return null;
        }
    }

    /// <summary>The custom target size (aspect-locked, clamped to x1..x4), or null when not in custom mode.</summary>
    public (int Width, int Height)? CustomTarget
    {
        get
        {
            if (!_scaleCustom.Checked || !_allowCustom) return null;

            if (TryParsePositiveInt(_widthBox.Text) is int w)
            {
                double factor = Math.Clamp((double)w / _sourceWidth, 1d, 4d);
                return (Round(_sourceWidth * factor), Round(_sourceHeight * factor));
            }

            if (TryParsePositiveInt(_heightBox.Text) is int h)
            {
                double factor = Math.Clamp((double)h / _sourceHeight, 1d, 4d);
                return (Round(_sourceWidth * factor), Round(_sourceHeight * factor));
            }

            return null;
        }
    }

    public static string BuildSourceLabel(IReadOnlyList<string> inputPaths)
    {
        if (inputPaths.Count <= 1)
        {
            return Path.GetFileName(inputPaths[0]);
        }

        return L.Format("UpscaleImagePickerForm_0_selected_files_dd068a4b",inputPaths.Count);
    }

    private void RefreshCustomEnabled()
    {
        RefreshCudaOption();
        bool on = _scaleCustom.Checked && _allowCustom;
        _widthBox.Enabled = on;
        _heightBox.Enabled = on;
        _widthBox.ForeColor = on ? FrameShiftTheme.TextPrimary : FrameShiftTheme.TextMuted;
        _heightBox.ForeColor = on ? FrameShiftTheme.TextPrimary : FrameShiftTheme.TextMuted;

        if (on && string.IsNullOrWhiteSpace(_widthBox.Text))
        {
            _updatingFields = true;
            _widthBox.Text = (_sourceWidth * 4).ToString(CultureInfo.InvariantCulture);
            _heightBox.Text = (_sourceHeight * 4).ToString(CultureInfo.InvariantCulture);
            _updatingFields = false;
        }
    }

    private void OnWidthTyped()
    {
        if (_updatingFields || !_scaleCustom.Checked) return;
        if (TryParsePositiveInt(_widthBox.Text) is not int w) return;

        _updatingFields = true;
        _heightBox.Text = Math.Max(1, (int)Math.Round(w / _ratio)).ToString(CultureInfo.InvariantCulture);
        _updatingFields = false;
    }

    private void OnHeightTyped()
    {
        if (_updatingFields || !_scaleCustom.Checked) return;
        if (TryParsePositiveInt(_heightBox.Text) is not int h) return;

        _updatingFields = true;
        _widthBox.Text = Math.Max(1, (int)Math.Round(h * _ratio)).ToString(CultureInfo.InvariantCulture);
        _updatingFields = false;
    }

    private void SelectModel(string modelId)
    {
        var model = UpscaleModelCatalog.GetById(modelId) ??
            (_videoMode ? UpscaleModelCatalog.GetDefaultVideo() : UpscaleModelCatalog.GetDefault());
        _selectedModelId = model.Id;
        _descriptionLabel.Text = model.Summary;
        RefreshCudaOption();
    }

    private void RefreshCudaOption()
    {
        if (_cudaOption is null) return;
        _cudaOption.Enabled = !_scaleCustom.Checked &&
            UpscaleVideoSettings.SupportsExperimentalCuda(_selectedModelId, _scale2.Checked ? 2 : _scale4.Checked ? 4 : 3);
        if (!_cudaOption.Enabled) _cudaOption.Checked = false;
    }

    private static int Round(double value) => Math.Max(1, (int)Math.Round(value));

    private static int? TryParsePositiveInt(string? text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : null;

    private static RadioButton CreateScaleRadio(string text) => new()
    {
        Text = text, AutoSize = true, ForeColor = FrameShiftTheme.TextPrimary, UseVisualStyleBackColor = true
    };
}
