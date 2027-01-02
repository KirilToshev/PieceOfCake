using Microsoft.Extensions.Localization;

namespace PieceOfCake.Core.Common.Resources;

public class UserErrors : IUserErrors
{
    private readonly IStringLocalizer<UserErrors> _localizer;

    public UserErrors (IStringLocalizer<UserErrors> localizer)
    {
        _localizer = localizer;
    }

    public string NameIsMandatory => GetString(nameof(NameIsMandatory));

    public string NameExceedsMaxLength => GetString(nameof(NameExceedsMaxLength));

    public string NameAlreadyExists => GetString(nameof(NameAlreadyExists));

    public string SequenceContainsNoElements => GetString(nameof(SequenceContainsNoElements));

    public string IdNotFound => GetString(nameof(IdNotFound));

    public string IdMismatch => GetString(nameof(IdMismatch));

    public string NameBelowMinLength => GetString(nameof(NameBelowMinLength));

    public string QuantityMustBeGraterThanZero => GetString(nameof(QuantityMustBeGraterThanZero));

    public string DescriptionExceedsMaxLength => GetString(nameof(DescriptionExceedsMaxLength));

    public string DescriptionIsMandatory => GetString(nameof(DescriptionIsMandatory));

    public string ServingSizeMustBeGraterThanOne => GetString(nameof(ServingSizeMustBeGraterThanOne));

    public string InvalidStateTransition => GetString(nameof(InvalidStateTransition));

    public string IngredientAlreadyExists => GetString(nameof(IngredientAlreadyExists));

    public string IngredientNeedsProduct => GetString(nameof(IngredientNeedsProduct));

    public string ItemIsInUse => GetString(nameof(ItemIsInUse));

    public string OnlyAdminCanSearchPrivateDishes => GetString(nameof(OnlyAdminCanSearchPrivateDishes));

    public string OnlyEditorCanChange => GetString(nameof(OnlyEditorCanChange));

    public string OnlyOwnerCanChange => GetString(nameof(OnlyOwnerCanChange));

    public string OnlyOwnerOrEditorCanChange => GetString(nameof(OnlyOwnerOrEditorCanChange));

    public string PeriodStartDateLaterThanEndDate => GetString(nameof(PeriodStartDateLaterThanEndDate));

    public string MenuMustHaveAtLeastOneServing => GetString(nameof(MenuMustHaveAtLeastOneServing));

    public string ProductsAreInSameDish => GetString(nameof(ProductsAreInSameDish));

    public string StartDateIsMandatory => GetString(nameof(StartDateIsMandatory));

    public string EndDateIsMandatory => GetString(nameof(EndDateIsMandatory));

    public string MealsWithoutDishes => GetString(nameof(MealsWithoutDishes));

    public string DishMustHaveIngredients => GetString(nameof(DishMustHaveIngredients));

    public string MenuMustHaveAtleastOnePerson => GetString(nameof(MenuMustHaveAtleastOnePerson));

    public string MenuDishesNotAvailable => GetString(nameof(MenuDishesNotAvailable));

    public string MenuExceedsMaxDays => GetString(nameof(MenuExceedsMaxDays));

    public string MenuExceedsMaxPeople => GetString(nameof(MenuExceedsMaxPeople));

    public string MenuHasChanged => GetString(nameof(MenuHasChanged));

    public string MenuHasMorePeople => GetString(nameof(MenuHasMorePeople));

    public string MenuHasNoFreePlace => GetString(nameof(MenuHasNoFreePlace));

    public string MenuPeopleMustBeUnique => GetString(nameof(MenuPeopleMustBeUnique));

    public string MenuPersonNeedsUserOrName => GetString(nameof(MenuPersonNeedsUserOrName));

    public string MenuPlaceHasUser => GetString(nameof(MenuPlaceHasUser));

    public string MenuPlaceNotFound => GetString(nameof(MenuPlaceNotFound));

    public string AlreadyInMenu => GetString(nameof(AlreadyInMenu));

    public string InvitationNotFound => GetString(nameof(InvitationNotFound));

    public string DishMustHaveMenuOfTheDayType => GetString(nameof(DishMustHaveMenuOfTheDayType));

    public string MealOfTheDayTypeAlreadyExists => GetString(nameof(MealOfTheDayTypeAlreadyExists));

    public string ServingSizeMustBeLessThanByteLimit => GetString(nameof(ServingSizeMustBeLessThanByteLimit));

    public string CodeIsWrong => GetString(nameof(CodeIsWrong));

    public string DisplayNameHasAtSign => GetString(nameof(DisplayNameHasAtSign));

    public string EmailAlreadyExists => GetString(nameof(EmailAlreadyExists));

    public string EmailIsInvalid => GetString(nameof(EmailIsInvalid));

    public string EmailNotConfirmed => GetString(nameof(EmailNotConfirmed));

    public string EmailNotFound => GetString(nameof(EmailNotFound));

    public string LanguageNotFound => GetString(nameof(LanguageNotFound));

    public string LoginFailed => GetString(nameof(LoginFailed));

    public string LoginLockedOut => GetString(nameof(LoginLockedOut));

    public string OwnAdminAccount => GetString(nameof(OwnAdminAccount));

    public string OwnAdminRole => GetString(nameof(OwnAdminRole));

    public string OwnManageAdmin => GetString(nameof(OwnManageAdmin));

    public string PageNotFound => GetString(nameof(PageNotFound));

    public string PageSizeIsInvalid => GetString(nameof(PageSizeIsInvalid));

    public string PasswordIsWrong => GetString(nameof(PasswordIsWrong));

    public string PasswordRequiresDigit => GetString(nameof(PasswordRequiresDigit));

    public string PasswordRequiresLower => GetString(nameof(PasswordRequiresLower));

    public string PasswordRequiresSymbol => GetString(nameof(PasswordRequiresSymbol));

    public string PasswordRequiresUpper => GetString(nameof(PasswordRequiresUpper));

    public string PasswordTooShort => GetString(nameof(PasswordTooShort));

    public string TooManyTries => GetString(nameof(TooManyTries));

    public string UsersNotFound => GetString(nameof(UsersNotFound));

    public string DishHasTooManyPictures => GetString(nameof(DishHasTooManyPictures));

    public string PictureIsInvalid => GetString(nameof(PictureIsInvalid));

    public string PictureIsTooLarge => GetString(nameof(PictureIsTooLarge));

    public string PictureNotFound => GetString(nameof(PictureNotFound));

    public string PictureSpaceIsFull => GetString(nameof(PictureSpaceIsFull));

    public string DishReviewIsOutdated => GetString(nameof(DishReviewIsOutdated));

    public string DishWithoutOwner => GetString(nameof(DishWithoutOwner));

    public string OnlyOwnerCanAskForReview => GetString(nameof(OnlyOwnerCanAskForReview));

    public string RejectionReasonExceedsMaxLength => GetString(nameof(RejectionReasonExceedsMaxLength));

    public string RejectionReasonIsMandatory => GetString(nameof(RejectionReasonIsMandatory));

    private string GetString (string name) => _localizer[name]!;
}
